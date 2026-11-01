using Microsoft.AspNetCore.Identity;

namespace Tandem.Domain;

public class User : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = "";

    public ThemePreference Theme { get; set; } = ThemePreference.System;
}
