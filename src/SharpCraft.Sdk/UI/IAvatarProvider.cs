namespace SharpCraft.Sdk.UI;

/// <summary>
/// Provides avatar information for the current user.
/// </summary>
public interface IAvatarProvider
{
    /// <summary>
    /// Gets the name of the user.
    /// </summary>
    string Name
    {
        get;
    }

    /// <summary>
    /// Gets the GUI texture of the user's avatar.
    /// </summary>
    GuiTextureId? AvatarTextureId
    {
        get;
    }

    /// <summary>
    /// Whether the avatar is valid and loaded.
    /// </summary>
    bool IsValid
    {
        get;
    }
}