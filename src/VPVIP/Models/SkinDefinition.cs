namespace VPVIP.Models;

public sealed record SkinDefinition(
    string Id,
    string DisplayName,
    string Description,
    string ResourceUri)
{
    public override string ToString() => DisplayName;
}
