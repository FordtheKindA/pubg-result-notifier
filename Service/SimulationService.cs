using System.Net.Http.Json;
using System.Text.Json;
using ServicePractice.Models;

namespace ServicePractice.Services;

public class SimulationService
{
    private readonly HttpClient _httpClient;

    private static readonly JsonSerializerOptions _jsonOptions =
        new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            PropertyNameCaseInsensitive = true
        };

    public SimulationService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    } 

    public async Task<SimulationResponse> SimulateAsync(
        SimulationRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "simulate",
            request,
            _jsonOptions,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<SimulationResponse>(
                _jsonOptions,
                cancellationToken);

        return result
            ?? throw new InvalidOperationException(
                "Simulation API returned an empty response");
    }
}