using ServicePractice.Models;
using System.Text.Json;
using System.Net.Http.Headers;

namespace ServicePractice.Services;

public class DiscordBotService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public DiscordBotService(
        HttpClient httpClient,
        IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }
    public async Task<List<DiscordChannel>> GetChannelsAsync(
    CancellationToken cancellationToken = default)
    {
        string botToken = _configuration["Discord:BotToken"] 
        ?? throw new InvalidOperationException("BotToken is missing");

        string guildId = _configuration["Discord:GuildId"]
        ?? throw new InvalidOperationException("GuildId is missing");

        string url =
        $"https://discord.com/api/v10/guilds/{guildId}/channels";
        
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization =
        new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bot",
            botToken
        );
        
        using var response =
        await _httpClient.SendAsync(request,cancellationToken);
        response.EnsureSuccessStatusCode();
        
        string json =
        await response.Content.ReadAsStringAsync(cancellationToken);

    return JsonSerializer.Deserialize<List<DiscordChannel>>(
        json,
        new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }
    )?? throw new InvalidOperationException("Failed to deserialize Discord channels");
    
    }

    public async Task<DiscordChannel> CreateChannelAsync(
    string channelName,
    CancellationToken cancellationToken = default)
    {
       string botToken = _configuration["Discord:BotToken"] 
        ?? throw new InvalidOperationException("BotToken is missing");

        string guildId = _configuration["Discord:GuildId"]
        ?? throw new InvalidOperationException("GuildId is missing");

        string url =
        $"https://discord.com/api/v10/guilds/{guildId}/channels";
        
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization =
        new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bot",
            botToken
        );
        var body = new
        {
            name = channelName,
            type = 0
        };
        request.Content = new StringContent(
            JsonSerializer.Serialize(body),
            System.Text.Encoding.UTF8,
            "application/json"
        );
        using var response =
        await _httpClient.SendAsync(request,cancellationToken);
        response.EnsureSuccessStatusCode();
        
        string json =
        await response.Content.ReadAsStringAsync(cancellationToken);

        return JsonSerializer.Deserialize<DiscordChannel>(
        json,
        new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }
    )?? throw new InvalidOperationException("Failed to deserialize create Discord channels");
    }

    public async Task<DiscordChannel> GetOrCreateChannelAsync  (
    string channelName,
    CancellationToken cancellationToken = default){                                                    
        var channels = await GetChannelsAsync(cancellationToken);                                                  
        var exist =  channels.FirstOrDefault(x=>x.Name==channelName&& x.Type==0); 
        if(exist==null){  
            var channeled = await CreateChannelAsync (channelName,cancellationToken);
            return channeled; 
        }else{
            return exist;
        }  
    } 

    public async Task SendMessageAsync(
    string channelId,
    string message,
    CancellationToken cancellationToken = default){
    string botToken = _configuration["Discord:BotToken"]
        ?? throw new InvalidOperationException("BotToken is missing");

    string url =
        $"https://discord.com/api/v10/channels/{channelId}/messages";

    using var request = new HttpRequestMessage(HttpMethod.Post, url);

    request.Headers.Authorization =
        new AuthenticationHeaderValue("Bot", botToken);

    var body = new
    {
        content = message
    };

    request.Content = new StringContent(
        JsonSerializer.Serialize(body),
        System.Text.Encoding.UTF8,
        "application/json"
    );

    using var response =
        await _httpClient.SendAsync(request, cancellationToken);

    response.EnsureSuccessStatusCode();
    }
}