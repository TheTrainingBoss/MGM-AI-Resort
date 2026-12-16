namespace MgmAiResort.Core.Configuration;

/// <summary>
/// Azure OpenAI settings, read from the "AzureOpenAI" configuration section
/// (dotnet user-secrets in development).
/// </summary>
public sealed class AzureOpenAISettings
{
    public const string SectionName = "AzureOpenAI";

    /// <summary>Resource endpoint, e.g. https://my-resource.openai.azure.com/</summary>
    public string? Endpoint { get; set; }

    /// <summary>Chat model deployment name, e.g. gpt-4.1 or gpt-5-mini.</summary>
    public string? Deployment { get; set; }

    /// <summary>Alias for <see cref="Deployment"/> so either key works in user secrets.</summary>
    public string? Model { get; set; }

    /// <summary>Optional API key. When empty, DefaultAzureCredential (az login, VS, managed identity) is used.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Optional embedding deployment for the restaurant menu vector index, e.g. text-embedding-3-small.
    /// When empty, a local hashing embedder is used so the demo still works.</summary>
    public string? EmbeddingDeployment { get; set; }

    /// <summary>Optional tenant id for DefaultAzureCredential.</summary>
    public string? TenantId { get; set; }

    public string? ChatDeployment => string.IsNullOrWhiteSpace(Deployment) ? Model : Deployment;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Endpoint) && !string.IsNullOrWhiteSpace(ChatDeployment);
}
