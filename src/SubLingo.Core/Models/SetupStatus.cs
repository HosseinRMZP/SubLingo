namespace SubLingo.Models;

public sealed record SetupStatus(
    bool VlcInstalled,
    bool VlcConnected,
    bool OllamaInstalled,
    bool OllamaConnected,
    bool ModelInstalled,
    string VlcMessage,
    string OllamaMessage,
    string ModelMessage)
{
    public bool Ready => VlcConnected && OllamaConnected && ModelInstalled;
}
