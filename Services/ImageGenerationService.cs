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
        var model = _configuration["DashScope:Model"] ?? "qwen-image-2.0-pro";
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
                size = "1080*1350",
                n = 1
            }
        };

        var json = JsonSerializer.Serialize(payload);

        var submitRequest = new HttpRequestMessage(HttpMethod.Post,
            $"{baseUrl}/services/aigc/multimodal-generation/generation")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        submitRequest.Headers.Add("Authorization", $"Bearer {apiKey}");

        var submitResponse = await _httpClient.SendAsync(submitRequest, cancellationToken);
        var submitBody = await submitResponse.Content.ReadAsStringAsync(cancellationToken);

        if (!submitResponse.IsSuccessStatusCode)
        {
            throw new Exception(
                $"DashScope request failed ({submitResponse.StatusCode}): {submitBody}");
        }

        using var submitDoc = JsonDocument.Parse(submitBody);
        var output = submitDoc.RootElement.GetProperty("output");

        if (output.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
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

                    var result = await _cloudinaryService.UploadImageWithLogo(imageUrl);
                    return result;
                }
            }
        }

        _logger.LogError("[DashScope] Generation succeeded but no image found. Response body: {ResponseBody}", submitBody);
        throw new Exception("DashScope completed but did not return an image.");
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
