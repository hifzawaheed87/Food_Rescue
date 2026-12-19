namespace FoodRescue.Services;

public interface IFoodImageService
{
    Task<string> SaveFoodImageAsync(IFormFile file);
    void DeleteFoodImageIfExists(string? relativePath);
}

public class LocalFoodImageService : IFoodImageService
{
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB
    private readonly IWebHostEnvironment _env;

    public LocalFoodImageService(IWebHostEnvironment env)
    {
        _env = env;
    }

    public async Task<string> SaveFoodImageAsync(IFormFile file)
    {
        if (file == null || file.Length == 0)
            throw new InvalidOperationException("Please upload a valid food image file.");

        if (file.Length > MaxFileSizeBytes)
            throw new InvalidOperationException("Food image must be smaller than 5 MB.");

        string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new InvalidOperationException("Only .jpg, .jpeg, .png, and .webp images are allowed.");

        string uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "foods");
        Directory.CreateDirectory(uploadsFolder);

        string fileName = $"{Guid.NewGuid():N}{ext}";
        string fullPath = Path.Combine(uploadsFolder, fileName);

        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);

        return $"/uploads/foods/{fileName}";
    }

    public void DeleteFoodImageIfExists(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || !relativePath.StartsWith("/uploads/foods/"))
            return;

        string cleanRelative = relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        string fullPath = Path.Combine(_env.WebRootPath, cleanRelative);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }
}
