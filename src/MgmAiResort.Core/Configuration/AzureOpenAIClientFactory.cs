using System.ClientModel;
using System.ClientModel.Primitives;
using Azure.Identity;
using Microsoft.Extensions.AI;
using OpenAI;

namespace MgmAiResort.Core.Configuration;

/// <summary>
/// Creates Microsoft.Extensions.AI clients for Azure OpenAI.
/// Uses the Azure OpenAI v1 endpoint (https://{resource}.openai.azure.com/openai/v1/) with the
/// standard OpenAI SDK, which is what Agent Framework's OpenAI extensions build on.
/// </summary>
public static class AzureOpenAIClientFactory
{
    private const string CognitiveServicesScope = "https://cognitiveservices.azure.com/.default";

    public static OpenAIClient CreateOpenAIClient(AzureOpenAISettings settings)
    {
        if (!settings.IsConfigured)
        {
            throw new InvalidOperationException(
                "Azure OpenAI is not configured. Set AzureOpenAI:Endpoint and AzureOpenAI:Deployment in user secrets.");
        }

        var options = new OpenAIClientOptions
        {
            Endpoint = BuildV1Endpoint(settings.Endpoint!),
            NetworkTimeout = TimeSpan.FromMinutes(3),
        };

        if (!string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            return new OpenAIClient(new ApiKeyCredential(settings.ApiKey), options);
        }

        var credential = new DefaultAzureCredential(new DefaultAzureCredentialOptions
        {
            TenantId = string.IsNullOrWhiteSpace(settings.TenantId) ? null : settings.TenantId,
        });

        return new OpenAIClient(new BearerTokenPolicy(credential, CognitiveServicesScope), options);
    }

    public static IChatClient CreateChatClient(OpenAIClient client, AzureOpenAISettings settings) =>
        client.GetChatClient(settings.ChatDeployment!).AsIChatClient();

    public static IEmbeddingGenerator<string, Embedding<float>>? CreateEmbeddingGenerator(OpenAIClient client, AzureOpenAISettings settings) =>
        string.IsNullOrWhiteSpace(settings.EmbeddingDeployment)
            ? null
            : client.GetEmbeddingClient(settings.EmbeddingDeployment).AsIEmbeddingGenerator();

    /// <summary>Accepts the bare resource endpoint or one that already ends in /openai/v1.</summary>
    internal static Uri BuildV1Endpoint(string endpoint)
    {
        var trimmed = endpoint.Trim().TrimEnd('/');
        if (trimmed.EndsWith("/openai/v1", StringComparison.OrdinalIgnoreCase))
        {
            return new Uri(trimmed + "/");
        }

        if (trimmed.EndsWith("/openai", StringComparison.OrdinalIgnoreCase))
        {
            return new Uri(trimmed + "/v1/");
        }

        return new Uri(trimmed + "/openai/v1/");
    }
}
