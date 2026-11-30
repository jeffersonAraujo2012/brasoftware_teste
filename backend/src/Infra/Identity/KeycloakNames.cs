namespace Infra.Identity;

// Keycloak keeps first and last names apart, and its default user profile asks for both: a one-word name is
// repeated as the last name, so the person is never asked to fill it in on the first login.
public static class KeycloakNames
{
    public static (string FirstName, string LastName) Split(string fullName)
    {
        var names = fullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return (names[0], names.Length > 1 ? names[1] : names[0]);
    }
}
