namespace CarTrack.Api.Documentation;

internal sealed record VersionContract(bool RequiresMatch, bool ReturnsTag);
internal static class VersionContractExtensions
{
    public static RouteHandlerBuilder WithVersionContract(this RouteHandlerBuilder builder, bool requiresMatch = false, bool returnsTag = true) =>
        builder.WithMetadata(new VersionContract(requiresMatch, returnsTag));
}
