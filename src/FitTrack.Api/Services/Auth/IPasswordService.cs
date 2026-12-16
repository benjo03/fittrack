namespace FitTrack.Api.Services.Auth;

public sealed record HashedPassword(string Hash, string Salt);

public interface IPasswordService
{
    HashedPassword Hash(string password);

    bool Verify(string password, string hash, string salt);
}
