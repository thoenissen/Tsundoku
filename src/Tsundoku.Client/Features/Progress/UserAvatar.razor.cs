using System.Globalization;

using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Account;

namespace Tsundoku.Client.Features.Progress;

/// <summary>
/// Avatar of a user, or the first letter of the name if there is none
/// </summary>
/// <remarks>
/// The avatar is decorative: the name has to be part of the text next to it.
/// </remarks>
public partial class UserAvatar
{
    #region Properties

    /// <summary>
    /// User
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required UserDto User { get; set; }

    /// <summary>
    /// First letter of the name, which can consist of several characters
    /// </summary>
    private string Initial => StringInfo.GetNextTextElement(User.DisplayName.Trim()).ToUpper(CultureInfo.CurrentCulture);

    #endregion // Properties
}