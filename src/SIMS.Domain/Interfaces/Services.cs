namespace SIMS.Domain.Interfaces;

/// <summary>Salted password hashing. Declared in the domain because User.Login() needs it.</summary>
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}
