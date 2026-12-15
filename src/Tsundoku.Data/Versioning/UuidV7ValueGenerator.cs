using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace Tsundoku.Data.Versioning;

/// <summary>
/// Generates UUID v7 identifiers for entities added without an identifier
/// </summary>
public sealed class UuidV7ValueGenerator : ValueGenerator<Guid>
{
    #region ValueGenerator

    /// <inheritdoc/>
    public override bool GeneratesTemporaryValues => false;

    /// <inheritdoc/>
    public override Guid Next(EntityEntry entry)
    {
        return Guid.CreateVersion7();
    }

    #endregion // ValueGenerator
}