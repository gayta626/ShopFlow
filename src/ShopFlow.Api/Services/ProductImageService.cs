

using ShopFlow.Api.Dtos.Products;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Repositories;
using SixLabors.ImageSharp;

namespace ShopFlow.Api.Services;

public class ProductImageService
{
    private readonly IProductImageStorage _productImageStorage;
    private readonly IProductRepository _productRepository;
    private readonly IProductImageRepository _productImageRepository;

    public ProductImageService(IProductImageRepository productImageRepository, IProductRepository productRepository, IProductImageStorage productImageStorage)
    {
        _productImageRepository = productImageRepository;
        _productRepository = productRepository;
        _productImageStorage = productImageStorage;
    }

    public async Task<ProductImageResponse?> UploadAsync(int productId, IFormFile file, string? altText, int sortOrder, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string description = altText?.Trim() ?? string.Empty;
        if (description.Length > 200)
            throw new ArgumentException("Mô tả ảnh không được quá 200 ký tự.", nameof(altText));
        if (sortOrder < 0)
            throw new ArgumentException("Thứ tự ảnh không được nhỏ hơn 0.", nameof(sortOrder));

        var product = await _productRepository.GetByIdAsync(productId);
        if (product == null) return null;
        var fileName = await _productImageStorage.SaveAsync(file, cancellationToken);

        var image = new ProductImage
        {
            ProductId = productId,
            FileName = fileName,
            AltText = description,
            SortOrder = sortOrder
        };

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            _productImageRepository.Add(image);
            await _productImageRepository.SaveChangeAsync();
        }
        catch (Exception saveError)
        {
            try
            {
                // Request đã hủy vẫn cần dọn file vừa lưu nếu ghi DB thất bại.
                await _productImageStorage.DeleteAsync(fileName, CancellationToken.None);
            }
            catch (Exception cleanupError)
            {
                throw new AggregateException("Lưu thông tin ảnh thất bại và không dọn được file.", saveError, cleanupError);
            }
            throw;
        }

        return new ProductImageResponse
        {
            Id = image.Id,
            ProductId = image.ProductId,
            FileName = image.FileName,
            Url = $"/images/products/{image.FileName}",
            AltText = image.AltText,
            SortOrder = image.SortOrder
        };
    }

    public async Task<bool> DeleteAsync(int productId, int ImageId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var image = await _productImageRepository.GetByIdAsync(productId, ImageId);
        if (image == null) return false;

        _productImageRepository.Remove(image);
        await _productImageRepository.SaveChangeAsync();
        await _productImageStorage.DeleteAsync(image.FileName, CancellationToken.None);

        return true;
    }

    public async Task<List<ProductImageResponse>?> GetAdminByProductIdAsync(int productId)
    {
        var product = await _productRepository.GetByIdAsync(productId);
        if (product == null) return null;

        var images = await _productImageRepository.GetByProductIdAsync(productId);
        return images.Select(image => new ProductImageResponse
        {
            Id = image.Id,
            ProductId = image.ProductId,
            FileName = image.FileName,
            Url = $"/images/products/{image.FileName}",
            AltText = image.AltText,
            SortOrder = image.SortOrder
        }).ToList();
    }

    public async Task<List<ProductImageResponse>?> GetPublicByProductIdAsync(int productId)
    {
        var product = await _productRepository.GetByIdAsync(productId);
        if (product == null || product.IsActive == false)
        {
            return null;
        }
        var images = await _productImageRepository.GetByProductIdAsync(productId);
        var listImages = new List<ProductImageResponse>();
        foreach (var image in images)
        {
            var i = new ProductImageResponse
            {
                Id = image.Id,
                ProductId = product.Id,
                FileName = image.FileName,
                Url = $"/images/products/{image.FileName}",
                AltText = image.AltText,
                SortOrder = image.SortOrder
            };
            listImages.Add(i);
        }
        return listImages;
    }
}
