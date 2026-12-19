namespace RTSEngine.Core;

// Engine identity, readable at runtime by any consumer (logs, debug UI,
// and the future network handshake).
public static class EngineInfo
{
    // Semantic version of the engine source. Kept in step with the root
    // VERSION file: both change in the same commit, and the release tag
    // points at that commit.
    public const string Version = "1.0.0";
}
