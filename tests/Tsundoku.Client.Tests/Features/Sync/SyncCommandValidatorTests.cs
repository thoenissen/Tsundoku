using System.Globalization;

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
    /// List prices with their validity
    /// </summary>
    public static TheoryData<string, bool> ListPrices => new()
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
    [MemberData(nameof(ListPrices))]
    public void ListPriceIsChecked(string listPrice, bool isValid)
    {
        AssertValidity(isValid,
                       Get<UpdateVolumeCommand>() with
                                                  {
                                                      ListPrice = decimal.Parse(listPrice, CultureInfo.InvariantCulture)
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