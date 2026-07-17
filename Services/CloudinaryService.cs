using CloudinaryDotNet;
using CloudinaryDotNet.Actions;

namespace CampaignService.Services;

public class CloudinaryService
{
    private readonly Cloudinary _cloudinary;
    private readonly string _logoPublicId;
    private readonly ILogger<CloudinaryService> _logger;

    public CloudinaryService(IConfiguration configuration, ILogger<CloudinaryService> logger)
    {
        var cloudName = configuration["Cloudinary:CloudName"];
        var apiKey = configuration["Cloudinary:ApiKey"];
        var apiSecret = configuration["Cloudinary:ApiSecret"];
        _logoPublicId = configuration["Cloudinary:LogoPublicId"] ?? "";
        _logger = logger;

        var account = new Account(cloudName, apiKey, apiSecret);
        _cloudinary = new Cloudinary(account);
        _cloudinary.Api.Secure = true;
    }

    public async Task<string> UploadImageWithLogo(string imageUrl)
    {
        var publicId = $"campaigns/{Guid.NewGuid()}";

        var uploadParams = new ImageUploadParams
        {
            File = new FileDescription(imageUrl),
            PublicId = publicId,
            Format = "png",
            Transformation = new Transformation()
                .Overlay(new Layer().PublicId(_logoPublicId))
                .Gravity("north")
                .X(0).Y(100)
                .Width(179).Height(62).Crop("fit").Flags("layer_apply")
        };

        var uploadResult = await _cloudinary.UploadAsync(uploadParams);

        if (uploadResult.StatusCode != System.Net.HttpStatusCode.OK)
        {
            throw new Exception($"Cloudinary upload failed: {uploadResult.Error?.Message}");
        }

        _logger.LogInformation("[Cloudinary] Uploaded: {SecureUrl}", uploadResult.SecureUrl);
        return uploadResult.SecureUrl.ToString();
    }
}