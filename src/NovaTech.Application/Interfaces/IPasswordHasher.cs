namespace NovaTech.Application.Interfaces;

public interface IPasswordHasher
{
    string HashSenuelo { get; }
    string HashPassword(string password);
    bool VerifyPassword(string hashedPassword, string providedPassword);
}
