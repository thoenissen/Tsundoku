using System.Globalization;

using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests the validation of commands
/// </summary>
public sealed class SyncCommandValidatorTests
{
    #region Properties

    /// <summary>
    /// List prices and prices of order items with their validity
    /// </summary>
    public static TheoryData<string, bool> Prices => new()
                                                     {
                                                         { "0", true },
                                                         { "9.99", true },
                                                         { "9.990", true },
                                                         { "99999999.99", true },
                                                         { "-0.01", false },
                                                         { "9.999", false },
                                                         { "100000000", false }
                                                     };

    #endregion // Properties

    #region Methods

    /// <summary>
    /// A valid command of every type passes the validation
    /// </summary>
    [Fact]
    public void ValidCommandsAreAccepted()
    {
        Assert.All(SyncTestData.CreateCommandsOfEveryType(), command => AssertValidity(true, command));
    }

    /// <summary>
    /// Missing identifiers are invalid for every command type
    /// </summary>
    [Fact]
    public void EmptyIdentifiersAreInvalid()
    {
        foreach (var command in SyncTestData.CreateCommandsOfEveryType())
        {
            AssertValidity(false,
                           command with
                                   {
                                       CommandId = Guid.Empty
                                   });
            AssertValidity(false,
                           command with
                                   {
                                       EntityId = Guid.Empty
                                   });
        }

        AssertValidity(false,
                       Get<CreateSeriesCommand>() with
                                                  {
                                                      CoverImageId = Guid.Empty
                                                  });
        AssertValidity(false,
                       Get<CreateEditionCommand>() with
                                                   {
                                                       SeriesId = Guid.Empty
                                                   });
        AssertValidity(false,
                       Get<CreateVolumeCommand>() with
                                                  {
                                                      EditionId = Guid.Empty
                                                  });
        AssertValidity(false,
                       Get<SetVolumeCoverCommand>() with
                                                    {
                                                        CoverImageId = Guid.Empty
                                                    });
        AssertValidity(false,
                       Get<SetSeriesCoverCommand>() with
                                                    {
                                                        CoverImageId = Guid.Empty
                                                    });
        AssertValidity(false,
                       Get<SetVolumeReadOverrideCommand>() with
                                                           {
                                                               UserId = Guid.Empty
                                                           });
        AssertValidity(false,
                       Get<SetVolumeReadOverrideCommand>() with
                                                           {
                                                               VolumeId = Guid.Empty
                                                           });
    }

    /// <summary>
    /// An unresolved scan needs a valid ISBN and the time of the scan, and its resolution a volume
    /// </summary>
    [Fact]
    public void ValuesOfUnresolvedScansAreChecked()
    {
        AssertValidity(false,
                       Get<CreateUnresolvedScanCommand>() with
                                                          {
                                                              Isbn = null!
                                                          });
        AssertValidity(false,
                       Get<CreateUnresolvedScanCommand>() with
                                                          {
                                                              Isbn = "9783551790018"
                                                          });
        AssertValidity(false,
                       Get<CreateUnresolvedScanCommand>() with
                                                          {
                                                              ScannedAt = default
                                                          });
        AssertValidity(false,
                       Get<ResolveUnresolvedScanCommand>() with
                                                           {
                                                               VolumeId = Guid.Empty
                                                           });
    }

    /// <summary>
    /// Missing identifiers of orders and volumes are invalid
    /// </summary>
    [Fact]
    public void EmptyIdentifiersOfOrderItemsAreInvalid()
    {
        AssertValidity(false,
                       Get<AddOrderItemCommand>() with
                                                  {
                                                      OrderId = Guid.Empty
                                                  });
        AssertValidity(false,
                       Get<AddOrderItemCommand>() with
                                                  {
                                                      VolumeId = Guid.Empty
                                                  });
        AssertItems(false,
                    CreateItem() with
                                 {
                                     Id = Guid.Empty
                                 });
        AssertItems(false,
                    CreateItem() with
                                 {
                                     VolumeId = Guid.Empty
                                 });
    }

    /// <summary>
    /// Required texts must be present
    /// </summary>
    /// <param name="text">Text</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void MissingRequiredTextsAreInvalid(string? text)
    {
        // A request can carry null, although the properties are declared as not nullable.
        AssertValidity(false,
                       Get<CreateSeriesCommand>() with
                                                  {
                                                      TitleRomaji = text!
                                                  });
        AssertValidity(false,
                       Get<UpdateSeriesCommand>() with
                                                  {
                                                      TitleRomaji = text!
                                                  });
        AssertValidity(false,
                       Get<CreateEditionCommand>() with
                                                   {
                                                       Name = text!
                                                   });
        AssertValidity(false,
                       Get<UpdateEditionCommand>() with
                                                   {
                                                       Name = text!
                                                   });
        AssertValidity(false,
                       Get<CreateOrderCommand>() with
                                                 {
                                                     Shop = text!
                                                 });
        AssertValidity(false,
                       Get<UpdateOrderCommand>() with
                                                 {
                                                     Shop = text!
                                                 });
    }

    /// <summary>
    /// Optional values can be missing
    /// </summary>
    [Fact]
    public void MissingOptionalValuesAreValid()
    {
        AssertValidity(true,
                       Get<CreateSeriesCommand>() with
                                                  {
                                                      TitleEnglish = null,
                                                      TitleNative = null,
                                                      CoverImageId = null,
                                                      AniListVolumeCount = null,
                                                      PublicationStatus = null
                                                  });
        AssertValidity(true,
                       Get<CreateEditionCommand>() with
                                                   {
                                                       Publisher = null
                                                   });
        AssertValidity(true,
                       Get<CreateVolumeCommand>() with
                                                  {
                                                      Label = null,
                                                      Isbn = null,
                                                      ReleaseDate = null,
                                                      ListPrice = null
                                                  });
        AssertValidity(true,
                       Get<SetVolumeCoverCommand>() with
                                                    {
                                                        CoverImageId = null
                                                    });
        AssertValidity(true,
                       Get<SetSeriesCoverCommand>() with
                                                    {
                                                        CoverImageId = null
                                                    });
    }

    /// <summary>
    /// Optional values of orders and their items can be missing
    /// </summary>
    [Fact]
    public void MissingOptionalValuesOfOrdersAreValid()
    {
        AssertValidity(true,
                       Get<CreateOrderCommand>() with
                                                 {
                                                     Url = null,
                                                     OrderNumber = null
                                                 });
        AssertValidity(true,
                       Get<UpdateOrderCommand>() with
                                                 {
                                                     Url = null,
                                                     OrderNumber = null
                                                 });
        AssertValidity(true,
                       Get<AddOrderItemCommand>() with
                                                  {
                                                      Price = null,
                                                      ExpectedDeliveryDate = null
                                                  });
        AssertValidity(true,
                       Get<UpdateOrderItemCommand>() with
                                                     {
                                                         Price = null,
                                                         ExpectedDeliveryDate = null
                                                     });
        AssertItems(true, CreateItem());
    }

    /// <summary>
    /// Texts can have the maximum length, but not more
    /// </summary>
    [Fact]
    public void TextLengthsAreLimited()
    {
        AssertText(SeriesLimits.TitleLength,
                   text => Get<CreateSeriesCommand>() with
                                                      {
                                                          TitleRomaji = text
                                                      });
        AssertText(SeriesLimits.TitleLength,
                   text => Get<CreateSeriesCommand>() with
                                                      {
                                                          TitleEnglish = text
                                                      });
        AssertText(SeriesLimits.TitleLength,
                   text => Get<UpdateSeriesCommand>() with
                                                      {
                                                          TitleNative = text
                                                      });
        AssertText(EditionLimits.NameLength,
                   text => Get<CreateEditionCommand>() with
                                                       {
                                                           Name = text
                                                       });
        AssertText(EditionLimits.PublisherLength,
                   text => Get<UpdateEditionCommand>() with
                                                       {
                                                           Publisher = text
                                                       });
        AssertText(VolumeLimits.LabelLength,
                   text => Get<CreateVolumeCommand>() with
                                                      {
                                                          Label = text
                                                      });
        AssertText(VolumeLimits.LabelLength,
                   text => Get<UpdateVolumeCommand>() with
                                                      {
                                                          Label = text
                                                      });
    }

    /// <summary>
    /// Texts of orders can have the maximum length, but not more
    /// </summary>
    [Fact]
    public void TextLengthsOfOrdersAreLimited()
    {
        AssertText(OrderLimits.ShopLength,
                   text => Get<CreateOrderCommand>() with
                                                     {
                                                         Shop = text
                                                     });
        AssertText(OrderLimits.OrderNumberLength,
                   text => Get<CreateOrderCommand>() with
                                                     {
                                                         OrderNumber = text
                                                     });
        AssertText(OrderLimits.ShopLength,
                   text => Get<UpdateOrderCommand>() with
                                                     {
                                                         Shop = text
                                                     });
        AssertText(OrderLimits.OrderNumberLength,
                   text => Get<UpdateOrderCommand>() with
                                                     {
                                                         OrderNumber = text
                                                     });

        const string prefix = "https://example.com/";

        AssertText(OrderLimits.UrlLength - prefix.Length,
                   text => Get<CreateOrderCommand>() with
                                                     {
                                                         Url = prefix + text
                                                     });
        AssertText(OrderLimits.UrlLength - prefix.Length,
                   text => Get<UpdateOrderCommand>() with
                                                     {
                                                         Url = prefix + text
                                                     });
    }

    /// <summary>
    /// The address of an order is an absolute address of a website
    /// </summary>
    /// <param name="url">Address</param>
    /// <param name="isValid">Whether the address is valid</param>
    [Theory]
    [InlineData("http://example.com", true)]
    [InlineData("https://example.com/orders?id=1#item", true)]
    [InlineData("HTTPS://example.com/orders/1", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,test", false)]
    [InlineData("ftp://example.com/orders/1", false)]
    [InlineData("example.com/orders/1", false)]
    [InlineData("/orders/1", false)]
    [InlineData("//example.com/orders/1", false)]
    [InlineData("https://", false)]
    [InlineData("https:example.com", false)]
    [InlineData("https://exa mple.com", false)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    public void UrlIsChecked(string url, bool isValid)
    {
        AssertValidity(isValid,
                       Get<CreateOrderCommand>() with
                                                 {
                                                     Url = url
                                                 });
        AssertValidity(isValid,
                       Get<UpdateOrderCommand>() with
                                                 {
                                                     Url = url
                                                 });
    }

    /// <summary>
    /// An order needs at least one item, and every item an identifier of its own
    /// </summary>
    [Fact]
    public void ItemsAreChecked()
    {
        var item = CreateItem();

        AssertItems(true, item, CreateItem());
        AssertItems(false);
        AssertItems(false,
                    item,
                    CreateItem() with
                                 {
                                     Id = item.Id
                                 });

        // A request can carry null for the list and its entries, although both are declared as not nullable.
        AssertItems(false, item, null!);
        AssertValidity(false,
                       Get<CreateOrderCommand>() with
                                                 {
                                                     Items = null!
                                                 });
    }

    /// <summary>
    /// Undefined enum values, which the deserializer accepts as numbers, are invalid
    /// </summary>
    [Fact]
    public void UndefinedEnumValuesAreInvalid()
    {
        AssertValidity(false,
                       Get<CreateSeriesCommand>() with
                                                  {
                                                      Type = (SeriesType)99
                                                  });
        AssertValidity(false,
                       Get<UpdateSeriesCommand>() with
                                                  {
                                                      PublicationStatus = (PublicationStatus)99
                                                  });
        AssertValidity(false,
                       Get<CreateEditionCommand>() with
                                                   {
                                                       Language = (EditionLanguage)99
                                                   });
        AssertValidity(false,
                       Get<SetVolumeStatusCommand>() with
                                                     {
                                                         Status = (VolumeStatus)99
                                                     });
    }

    /// <summary>
    /// The point in time of a receipt can be missing, but not empty
    /// </summary>
    [Fact]
    public void EmptyTimeOfReceiptIsInvalid()
    {
        AssertValidity(true,
                       Get<SetVolumeStatusCommand>() with
                                                     {
                                                         ReceivedAt = null
                                                     });
        AssertValidity(false,
                       Get<SetVolumeStatusCommand>() with
                                                     {
                                                         ReceivedAt = default(DateTimeOffset)
                                                     });
        AssertValidity(true,
                       Get<MarkVolumeReceivedCommand>() with
                                                        {
                                                            ReceivedAt = null
                                                        });
        AssertValidity(false,
                       Get<MarkVolumeReceivedCommand>() with
                                                        {
                                                            ReceivedAt = default(DateTimeOffset)
                                                        });
    }

    /// <summary>
    /// Numbers can be zero, but not negative
    /// </summary>
    [Fact]
    public void NegativeNumbersAreInvalid()
    {
        AssertValidity(true,
                       Get<CreateSeriesCommand>() with
                                                  {
                                                      AniListVolumeCount = 0
                                                  });
        AssertValidity(false,
                       Get<CreateSeriesCommand>() with
                                                  {
                                                      AniListVolumeCount = -1
                                                  });
        AssertValidity(true,
                       Get<CreateVolumeCommand>() with
                                                  {
                                                      Number = 0
                                                  });
        AssertValidity(false,
                       Get<UpdateVolumeCommand>() with
                                                  {
                                                      Number = -0.5m
                                                  });
    }

    /// <summary>
    /// A series needs a positive identifier of its medium on AniList
    /// </summary>
    /// <param name="aniListMediaId">Identifier of the medium on AniList</param>
    /// <param name="isValid">Whether the identifier is valid</param>
    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    public void AniListMediaIdIsChecked(int aniListMediaId, bool isValid)
    {
        AssertValidity(isValid,
                       Get<CreateSeriesCommand>() with
                                                  {
                                                      AniListMediaId = aniListMediaId
                                                  });
    }

    /// <summary>
    /// List prices must be storable without rounding
    /// </summary>
    /// <param name="listPrice">List price</param>
    /// <param name="isValid">Whether the price is valid</param>
    [Theory]
    [MemberData(nameof(Prices))]
    public void ListPriceIsChecked(string listPrice, bool isValid)
    {
        AssertValidity(isValid,
                       Get<UpdateVolumeCommand>() with
                                                  {
                                                      ListPrice = decimal.Parse(listPrice, CultureInfo.InvariantCulture)
                                                  });
    }

    /// <summary>
    /// Prices of order items must be storable without rounding
    /// </summary>
    /// <param name="price">Price</param>
    /// <param name="isValid">Whether the price is valid</param>
    [Theory]
    [MemberData(nameof(Prices))]
    public void PriceOfOrderItemIsChecked(string price, bool isValid)
    {
        var value = decimal.Parse(price, CultureInfo.InvariantCulture);

        AssertValidity(isValid,
                       Get<AddOrderItemCommand>() with
                                                  {
                                                      Price = value
                                                  });
        AssertValidity(isValid,
                       Get<UpdateOrderItemCommand>() with
                                                     {
                                                         Price = value
                                                     });
        AssertItems(isValid,
                    CreateItem() with
                                 {
                                     Price = value
                                 });
    }

    /// <summary>
    /// An ISBN consists of exactly 13 ASCII digits with a known prefix and a matching check digit
    /// </summary>
    /// <param name="isbn">ISBN</param>
    [Theory]
    [InlineData("")]
    [InlineData("978355179001")]
    [InlineData("97835517900190")]
    [InlineData("978-355179001")]
    [InlineData("978355179001X")]
    [InlineData("978355179001\u0669")]
    [InlineData("9783551790018")]
    [InlineData("4006381333931")]
    public void MalformedIsbnIsInvalid(string isbn)
    {
        AssertValidity(false,
                       Get<CreateVolumeCommand>() with
                                                  {
                                                      Isbn = isbn
                                                  });
    }

    /// <summary>
    /// Gets a valid command of a type
    /// </summary>
    /// <typeparam name="TCommand">Type of the command</typeparam>
    /// <returns>The command</returns>
    private static TCommand Get<TCommand>()
        where TCommand : SyncCommand
    {
        return SyncTestData.CreateCommandsOfEveryType()
                           .OfType<TCommand>()
                           .Single();
    }

    /// <summary>
    /// Creates a valid item of a new order without optional values
    /// </summary>
    /// <returns>The item</returns>
    private static CreateOrderItem CreateItem()
    {
        return new CreateOrderItem
               {
                   Id = Guid.CreateVersion7(),
                   VolumeId = Guid.CreateVersion7()
               };
    }

    /// <summary>
    /// Asserts whether a new order with items is valid
    /// </summary>
    /// <param name="isValid">Expected validity</param>
    /// <param name="items">Items</param>
    private static void AssertItems(bool isValid, params CreateOrderItem[] items)
    {
        AssertValidity(isValid,
                       Get<CreateOrderCommand>() with
                                                 {
                                                     Items = items
                                                 });
    }

    /// <summary>
    /// Asserts the maximum length of a text and that it must not contain a NUL character
    /// </summary>
    /// <param name="maxLength">Maximum length</param>
    /// <param name="create">Creates a command carrying the text</param>
    private static void AssertText(int maxLength, Func<string, SyncCommand> create)
    {
        AssertValidity(true, create(new string('a', maxLength)));
        AssertValidity(false, create(new string('a', maxLength + 1)));
        AssertValidity(false, create("a\0b"));
    }

    /// <summary>
    /// Asserts whether a command is valid
    /// </summary>
    /// <param name="isValid">Expected validity</param>
    /// <param name="command">Command</param>
    private static void AssertValidity(bool isValid, SyncCommand command)
    {
        Assert.Equal(isValid ? null : SyncCommandError.Invalid, SyncCommandValidator.Validate(command));
    }

    #endregion // Methods
}