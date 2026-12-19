using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TarkovPriceParser.Infrastructure;
using TarkovPriceParser.Models;
using Xunit;

namespace TarkovPriceParser.Tests;

public class TarkovDevApiClientTests
{
    private readonly Mock<HttpMessageHandler> _mockHttpHandler;
    private readonly HttpClient _httpClient;
    private readonly IMemoryCache _cache;
    private readonly Mock<ILogger<TarkovDevApiClient>> _mockLogger;
    private readonly TarkovApiOptions _options;

    public TarkovDevApiClientTests()
    {
        _mockHttpHandler = new Mock<HttpMessageHandler>();
        _httpClient = new HttpClient(_mockHttpHandler.Object);
        _cache = new MemoryCache(new MemoryCacheOptions());
        _mockLogger = new Mock<ILogger<TarkovDevApiClient>>();
        _options = new TarkovApiOptions
        {
            BaseHost = "https://json.tarkov.dev",
            CacheDurationMinutes = 3,
            Traders = new Dictionary<string, string>
            {
                ["trader1"] = "Прапор",
                ["trader2"] = "Терапевт"
            }
        };
    }

    [Fact]
    public async Task GetItemsAsync_WithValidResponse_ReturnsItems()
    {
        var itemsJson = @"{
            ""data"": {
                ""items"": {
                    ""item1"": {
                        ""id"": ""item1"",
                        ""name"": ""Test Item"",
                        ""basePrice"": 1000,
                        ""avg24hPrice"": 1200
                    }
                }
            }
        }";

        var tradersJson = @"{}";
        var itemsRuJson = @"{}";
        var tasksJson = @"{ ""data"": { ""tasks"": {} } }";
        var bartersJson = @"[]";

        SetupHttpMock(itemsJson, tradersJson, itemsRuJson, tasksJson, bartersJson);

        var client = CreateClient();
        var result = await client.GetItemsAsync(TarkovGameMode.Pve);

        Assert.NotEmpty(result);
        Assert.Single(result);
        Assert.Equal("item1", result[0].Id);
    }

    [Fact]
    public async Task GetItemsAsync_WithCachedData_ReturnsCachedResult()
    {
        var itemsJson = @"{
            ""data"": {
                ""items"": {
                    ""item1"": {
                        ""id"": ""item1"",
                        ""name"": ""Test Item"",
                        ""basePrice"": 1000
                    }
                }
            }
        }";

        var tradersJson = @"{}";
        var itemsRuJson = @"{}";
        var tasksJson = @"{ ""data"": { ""tasks"": {} } }";
        var bartersJson = @"[]";

        SetupHttpMock(itemsJson, tradersJson, itemsRuJson, tasksJson, bartersJson);

        var client = CreateClient();
        
        var result1 = await client.GetItemsAsync(TarkovGameMode.Pve);
        var result2 = await client.GetItemsAsync(TarkovGameMode.Pve);

        Assert.Equal(result1, result2);
        Assert.Single(result1);
    }

    [Fact]
    public void InvalidateCache_RemovesCachedData()
    {
        var itemsJson = @"{
            ""data"": {
                ""items"": {
                    ""item1"": {
                        ""id"": ""item1"",
                        ""name"": ""Test Item"",
                        ""basePrice"": 1000
                    }
                }
            }
        }";

        var tradersJson = @"{}";
        var itemsRuJson = @"{}";
        var tasksJson = @"{ ""data"": { ""tasks"": {} } }";
        var bartersJson = @"[]";

        SetupHttpMock(itemsJson, tradersJson, itemsRuJson, tasksJson, bartersJson);

        var client = CreateClient();
        var cacheKey = "tarkov_items_v6_Pve";

        _cache.Set(cacheKey, new List<TarkovItem>());
        Assert.True(_cache.TryGetValue(cacheKey, out _));

        client.InvalidateCache(TarkovGameMode.Pve);
        Assert.False(_cache.TryGetValue(cacheKey, out _));
    }

    [Fact]
    public async Task GetItemsAsync_WithEmptyItems_ReturnsEmptyList()
    {
        var itemsJson = @"{
            ""data"": {
                ""items"": {}
            }
        }";

        var tradersJson = @"{}";
        var itemsRuJson = @"{}";
        var tasksJson = @"{ ""data"": { ""tasks"": {} } }";
        var bartersJson = @"[]";

        SetupHttpMock(itemsJson, tradersJson, itemsRuJson, tasksJson, bartersJson);

        var client = CreateClient();
        var result = await client.GetItemsAsync(TarkovGameMode.Pve);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetItemsAsync_WithPvpMode_UsesRegularEndpoint()
    {
        var itemsJson = @"{
            ""data"": {
                ""items"": {
                    ""item1"": {
                        ""id"": ""item1"",
                        ""name"": ""Test Item"",
                        ""basePrice"": 1000
                    }
                }
            }
        }";

        var tradersJson = @"{}";
        var itemsRuJson = @"{}";
        var tasksJson = @"{ ""data"": { ""tasks"": {} } }";
        var bartersJson = @"[]";

        SetupHttpMock(itemsJson, tradersJson, itemsRuJson, tasksJson, bartersJson);

        var client = CreateClient();
        var result = await client.GetItemsAsync(TarkovGameMode.Pvp);

        Assert.NotEmpty(result);
    }

    private void SetupHttpMock(string itemsJson, string tradersJson, string itemsRuJson, string tasksJson, string bartersJson)
    {
        _mockHttpHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(req => req.RequestUri!.ToString().Contains("/items")),
                ItExpr.IsAny<CancellationToken>()
            )
            .ReturnsAsync(new HttpResponseMessage { Content = new StringContent(itemsJson) });

        _mockHttpHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(req => req.RequestUri!.ToString().Contains("/traders_ru")),
                ItExpr.IsAny<CancellationToken>()
            )
            .ReturnsAsync(new HttpResponseMessage { Content = new StringContent(tradersJson) });

        _mockHttpHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(req => req.RequestUri!.ToString().Contains("/items_ru")),
                ItExpr.IsAny<CancellationToken>()
            )
            .ReturnsAsync(new HttpResponseMessage { Content = new StringContent(itemsRuJson) });

        _mockHttpHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(req => req.RequestUri!.ToString().Contains("/tasks")),
                ItExpr.IsAny<CancellationToken>()
            )
            .ReturnsAsync(new HttpResponseMessage { Content = new StringContent(tasksJson) });

        _mockHttpHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(req => req.RequestUri!.ToString().Contains("/barters")),
                ItExpr.IsAny<CancellationToken>()
            )
            .ReturnsAsync(new HttpResponseMessage { Content = new StringContent(bartersJson) });

        _mockHttpHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(req => req.RequestUri!.ToString().Contains("/tasks_ru")),
                ItExpr.IsAny<CancellationToken>()
            )
            .ReturnsAsync(new HttpResponseMessage { Content = new StringContent(tradersJson) });
    }

    private TarkovDevApiClient CreateClient()
    {
        var options = Options.Create(_options);
        return new TarkovDevApiClient(_httpClient, _cache, _mockLogger.Object, options);
    }
}
