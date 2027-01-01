using System.Text.Json.Serialization;

using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Shared.Features.Sync;

/// <summary>
/// Intent-based change of the collection, sent from the client to the server
/// </summary>
/// <remarks>
/// The discriminator keeps its default name <c>$type</c>, because <c>type</c> is the name of a property of the series commands.
/// </remarks>
[JsonPolymorphic]
[JsonDerivedType(typeof(CreateSeriesCommand), "CreateSeries")]
[JsonDerivedType(typeof(UpdateSeriesCommand), "UpdateSeries")]
[JsonDerivedType(typeof(DeleteSeriesCommand), "DeleteSeries")]
[JsonDerivedType(typeof(SetSeriesCoverCommand), "SetSeriesCover")]
[JsonDerivedType(typeof(CreateEditionCommand), "CreateEdition")]
[JsonDerivedType(typeof(UpdateEditionCommand), "UpdateEdition")]
[JsonDerivedType(typeof(DeleteEditionCommand), "DeleteEdition")]
[JsonDerivedType(typeof(CreateVolumeCommand), "CreateVolume")]
[JsonDerivedType(typeof(UpdateVolumeCommand), "UpdateVolume")]
[JsonDerivedType(typeof(DeleteVolumeCommand), "DeleteVolume")]
[JsonDerivedType(typeof(SetVolumeStatusCommand), "SetVolumeStatus")]
[JsonDerivedType(typeof(SetVolumeCoverCommand), "SetVolumeCover")]
[JsonDerivedType(typeof(MarkVolumeReceivedCommand), "MarkVolumeReceived")]
[JsonDerivedType(typeof(SetVolumeReadOverrideCommand), "SetVolumeReadOverride")]
[JsonDerivedType(typeof(CreateOrderCommand), "CreateOrder")]
[JsonDerivedType(typeof(UpdateOrderCommand), "UpdateOrder")]
[JsonDerivedType(typeof(DeleteOrderCommand), "DeleteOrder")]
[JsonDerivedType(typeof(AddOrderItemCommand), "AddOrderItem")]
[JsonDerivedType(typeof(UpdateOrderItemCommand), "UpdateOrderItem")]
[JsonDerivedType(typeof(CancelOrderItemCommand), "CancelOrderItem")]
[JsonDerivedType(typeof(CreateUnresolvedScanCommand), "CreateUnresolvedScan")]
[JsonDerivedType(typeof(ResolveUnresolvedScanCommand), "ResolveUnresolvedScan")]
[JsonDerivedType(typeof(DismissUnresolvedScanCommand), "DismissUnresolvedScan")]
public abstract record SyncCommand
{
    #region Properties

    /// <summary>
    /// Identifier of the command (UUID v7), which lets the server recognize a repeated command
    /// </summary>
    /// <remarks>
    /// Repeating a command requires the same identifier, a different change requires a new one. A copy created using a <c>with</c> expression keeps the identifier.
    /// </remarks>
    [JsonRequired]
    public Guid CommandId { get; init; } = Guid.CreateVersion7();

    /// <summary>
    /// Identifier of the created, changed or deleted entity
    /// </summary>
    public required Guid EntityId { get; init; }

    /// <summary>
    /// Version of the entity the user acted on, or <c>0</c> if the command creates the entity
    /// </summary>
    public required long BaseVersion { get; init; }

    #endregion // Properties
}