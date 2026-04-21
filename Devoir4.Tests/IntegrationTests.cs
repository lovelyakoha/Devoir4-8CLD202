using Aspire.Hosting;
using Aspire.Hosting.Testing;
using System.Text.Json;
using Xunit;
using Aspire.Hosting;

namespace Devoir4.Tests
{
    public class IntegrationTests : IAsyncLifetime
    {
        private DistributedApplication? _app;
        private HttpClient? _apiClient;

        public async Task InitializeAsync()
        {
            var appHost = await DistributedApplicationTestingBuilder
                .CreateAsync<Projects.Devoir4_AppHost>();

            _app = await appHost.BuildAsync();
            await _app.StartAsync();

            _apiClient = _app.CreateHttpClient("apiservice");
            _apiClient.Timeout = TimeSpan.FromMinutes(2);
        }

        public async Task DisposeAsync()
        {
            if (_app != null)
                await _app.DisposeAsync();
            _apiClient?.Dispose();
        }

        [Fact]
        public async Task ApiService_GetPosts_ReturnsOk()
        {
            var response = await _apiClient!.GetAsync("/api/posts?pageNumber=1&pageSize=10");
            Assert.True(response.IsSuccessStatusCode,
                $"GET /api/posts retourne {response.StatusCode}");
        }

        [Fact]
        public async Task ApiService_GetPosts_ReturnsList()
        {
            var response = await _apiClient!.GetAsync("/api/posts?pageNumber=1&pageSize=10");
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync();
            var posts = JsonSerializer.Deserialize<List<JsonElement>>(content);
            Assert.NotNull(posts);
        }

        [Fact]
        public async Task ApiService_HealthCheck_ReturnsHealthy()
        {
            var response = await _apiClient!.GetAsync("/health");
            Assert.True(response.IsSuccessStatusCode,
                $"Health check retourne {response.StatusCode}");
        }

        [Fact]
        public async Task ApiService_GetNonExistentPost_ReturnsNotFound()
        {
            var response = await _apiClient!.GetAsync($"/api/posts/{Guid.NewGuid()}");
            Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task WebFrontend_Posts_ReturnsOk()
        {
            var webClient = _app!.CreateHttpClient("webfrontend");
            webClient.Timeout = TimeSpan.FromMinutes(2);
            var response = await webClient.GetAsync("/Posts");
            Assert.True(response.IsSuccessStatusCode,
                $"Page Posts retourne {response.StatusCode}");
        }
    }
}