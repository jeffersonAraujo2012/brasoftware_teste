namespace Domain.Enums;

// What the user may do in the system. Each profile is also a realm role in Keycloak.
public enum UserProfile
{
    Master,
    Manager,
    Buyer,
    Seller
}
