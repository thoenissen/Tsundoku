using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Server.Features.Sync;

namespace Tsundoku.Server.Features.Progress;

/// <summary>
/// Adapts the manual read states to changes of their volumes
/// </summary>
/// <remarks>
/// Only the tracked entities are changed. The <see cref="SyncCommandExecutor"/> saves them together with the change of the volume.
/// </remarks>
public sealed class VolumeReadOverrideUpdater
{
    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="VolumeReadOverrideUpdater"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    public VolumeReadOverrideUpdater(TsundokuDbContext context)
    {
        _context = context;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Deletes the overrides of all users for deleted volumes
    /// </summary>
    /// <param name="volumeIds">Identifiers of the volumes</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task RemoveOverridesAsync(IReadOnlyCollection<Guid> volumeIds, CancellationToken cancellationToken)
    {
        var overrides = await _context.VolumeReadOverrides
                                      .Where(readOverride => volumeIds.Contains(readOverride.VolumeId))
                                      .ToListAsync(cancellationToken);

        _context.VolumeReadOverrides.RemoveRange(overrides);
    }

    #endregion // Methods
}