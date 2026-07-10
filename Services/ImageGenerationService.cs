using System.Text;
using System.Text.Json;

namespace CampaignService.Services;

public class ImageGenerationService
{
    private readonly IConfiguration _configuration;
    private readonly HttpClient _httpClient;
    private readonly CloudinaryService _cloudinaryService;
    private readonly ILogger<ImageGenerationService> _logger;

    public ImageGenerationService(
        IConfiguration configuration,
        HttpClient httpClient,
        CloudinaryService cloudinaryService,
        ILogger<ImageGenerationService> logger)
    {
        _configuration = configuration;
        _httpClient = httpClient;
        _cloudinaryService = cloudinaryService;
        _logger = logger;
    }

    public async Task<string> GenerateImageAsync(string prompt, CancellationToken cancellationToken = default)
    {
        var apiKey = _configuration["DashScope:ApiKey"];
        var model = _configuration["DashScope:Model"] ?? "wan2.6-image";
        var baseUrl = _configuration["DashScope:BaseUrl"]
                      ?? "https://dashscope-intl.aliyuncs.com/api/v1";



        var payload = new
        {
            model,
            input = new
            {
                messages = new[]
                {
                    new
                    {
                        role = "user",
                        content = new object[]
                        {
                            new { text = prompt }
                        }
                    }
                }
            },
            parameters = new
            {
                enable_interleave = true
            }
        };

        var json = JsonSerializer.Serialize(payload);

        var submitRequest = new HttpRequestMessage(HttpMethod.Post,
            $"{baseUrl}/services/aigc/image-generation/generation")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        submitRequest.Headers.Add("X-DashScope-Async", "enable");
        submitRequest.Headers.Add("Authorization", $"Bearer {apiKey}");

        var submitResponse = await _httpClient.SendAsync(submitRequest, cancellationToken);
        var submitBody = await submitResponse.Content.ReadAsStringAsync(cancellationToken);

        if (!submitResponse.IsSuccessStatusCode)
        {
            throw new Exception(
                $"DashScope submit failed ({submitResponse.StatusCode}): {submitBody}");
        }

        using var submitDoc = JsonDocument.Parse(submitBody);
        var taskId = submitDoc.RootElement
            .GetProperty("output")
            .GetProperty("task_id")
            .GetString();

        _logger.LogInformation("[DashScope] Task submitted: {TaskId}", taskId);

        var taskUrl = $"{baseUrl}/tasks/{taskId}";
        var maxAttempts = 120;
        var delay = TimeSpan.FromSeconds(5);

// Additional retries when DashScope reports SUCCEEDED but no image yet
        var succeededWithoutImageRetries = 0;
        const int maxSucceededWithoutImageRetries = 3;

        for (int i = 0; i < maxAttempts; i++)
        {
            await Task.Delay(delay, cancellationToken);

            var pollRequest = new HttpRequestMessage(HttpMethod.Get, taskUrl);
            pollRequest.Headers.Add("Authorization", $"Bearer {apiKey}");
            var pollResponse = await _httpClient.SendAsync(pollRequest, cancellationToken);
            var pollBody = await pollResponse.Content.ReadAsStringAsync(cancellationToken);

            using var pollDoc = JsonDocument.Parse(pollBody);
            var output = pollDoc.RootElement.GetProperty("output");

            var status = output.TryGetProperty("task_status", out var statusProp)
                ? statusProp.GetString() ?? ""
                : "";

            _logger.LogInformation("[DashScope] Status: {Status} (attempt {Attempt})", status, i + 1);

            if (status == "FAILED")
            {
                var message = output.TryGetProperty("message", out var msgProp)
                    ? msgProp.GetString() ?? "Unknown error"
                    : "Unknown error";

                throw new Exception($"DashScope generation failed: {message}");
            }

           if (status == "SUCCEEDED")
{
    bool finished = output.TryGetProperty("finished", out var finishedProp)
        && finishedProp.ValueKind == JsonValueKind.True;

    if (output.TryGetProperty("choices", out var choices)
        && choices.GetArrayLength() > 0)
    {
        var contentItems = choices[0]
            .GetProperty("message")
            .GetProperty("content");

        foreach (var item in contentItems.EnumerateArray())
        {
            var imageUrl = TryGetImageFromContentItem(item);

            if (!string.IsNullOrWhiteSpace(imageUrl))
            {
                _logger.LogInformation("[DashScope] Image URL: {ImageUrl}", imageUrl);

                var result =
                    await _cloudinaryService.UploadImageWithLogo(imageUrl);

                return result;
            }
        }
    }

    // DashScope sometimes returns SUCCEEDED before the image is available.
    if (!finished &&
        succeededWithoutImageRetries < maxSucceededWithoutImageRetries)
    {
        succeededWithoutImageRetries++;

        _logger.LogWarning(
            "[DashScope] SUCCEEDED but image not ready yet. Retry {SucceededWithoutImageRetries}/{MaxSucceededWithoutImageRetries}",
            succeededWithoutImageRetries, maxSucceededWithoutImageRetries);

        continue;
    }

    _logger.LogError("[DashScope] SUCCEEDED but no image found after retries. Poll body: {PollBody}", pollBody);

    throw new Exception(
        "DashScope completed but did not return an image.");
}

            // Not finished yet — keep polling
        }

        throw new Exception("DashScope task timed out after 10 minutes");
    }

    private string? TryGetImageFromContentItem(JsonElement item)
    {
        string[] propertyNames = ["image", "image_url", "url", "file_url"];

        foreach (var prop in propertyNames)
        {
            if (item.TryGetProperty(prop, out var val))
            {
                var str = val.ValueKind == JsonValueKind.String
                    ? val.GetString()
                    : val.GetRawText();

                if (!string.IsNullOrEmpty(str) && str.StartsWith("http"))
                    return str;
            }
        }

        return null;
    }
}
