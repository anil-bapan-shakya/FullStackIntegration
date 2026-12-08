using System.Net.Http.Json;

namespace ClientApp.Services;

public sealed class ProductCatalogClient(HttpClient http, IConfiguration configuration)
{
    // Copilot-assisted optimization: reuse successful results to avoid repeat API calls on page revisits.
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _requestLock = new(1, 1);
    private readonly object _cacheLock = new();
    private Product[]? _cachedProducts;
    private DateTimeOffset _cacheExpiresAt;

    public async Task<Product[]> GetProductsAsync(CancellationToken cancellationToken = default)
    {
        if (TryGetCachedProducts(out var products))
        {
            return products;
        }

        await _requestLock.WaitAsync(cancellationToken);
        try
        {
            if (TryGetCachedProducts(out products))
            {
                return products;
            }

            var apiBaseUrl = configuration["ApiBaseUrl"]
                ?? throw new InvalidOperationException("The product API URL is not configured.");
            var productsUrl = new Uri(new Uri(apiBaseUrl), "api/productlist");
            var fetchedProducts = await http.GetFromJsonAsync<Product[]>(productsUrl, cancellationToken)
                ?? throw new System.Text.Json.JsonException("The product API returned a null response.");

            lock (_cacheLock)
            {
                _cachedProducts = fetchedProducts;
                _cacheExpiresAt = DateTimeOffset.UtcNow.Add(CacheDuration);
            }

            return fetchedProducts;
        }
        finally
        {
            _requestLock.Release();
        }
    }

    private bool TryGetCachedProducts(out Product[] products)
    {
        lock (_cacheLock)
        {
            if (_cachedProducts is not null && DateTimeOffset.UtcNow < _cacheExpiresAt)
            {
                products = _cachedProducts;
                return true;
            }

            products = [];
            return false;
        }
    }
}

public sealed class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Price { get; set; }
    public int Stock { get; set; }
    public ProductCategory? Category { get; set; }
}

public sealed class ProductCategory
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
