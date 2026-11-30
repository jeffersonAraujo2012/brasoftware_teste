namespace Api.Security;

// Realm roles in the "roles" claim of the access token. Each one is a user profile.
internal static class Roles
{
    public const string Master = "master";
    public const string Manager = "manager";
    public const string Buyer = "buyer";
    public const string Seller = "seller";
}

internal static class Policies
{
    // Every profile can see users.
    public const string ReadUsers = nameof(ReadUsers);

    // Master and manager create and edit users; managers never touch master users (ManageProfileHandler).
    public const string ManageUsers = nameof(ManageUsers);

    // Only master deletes, and never its own account (DeleteUserHandler).
    public const string DeleteUsers = nameof(DeleteUsers);
}
