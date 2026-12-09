using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Common;
using Agenda.Domain.Staff;

namespace Agenda.Application.Auth;

public sealed record LoginCommand(string Email, string Password);

public sealed record LoginResultDto(string AccessToken, DateTimeOffset ExpiresAt, string Name);

public sealed class AuthService(IStaffUserRepository users, IPasswordHasher hasher, IAccessTokenIssuer tokens)
{
    public async Task<LoginResultDto> LoginAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(command.Password))
            throw new InvalidCredentialsException();

        string email;
        try
        {
            email = StaffUser.NormalizeEmail(command.Email);
        }
        catch (DomainException)
        {
            throw new InvalidCredentialsException(); // Un correo mal escrito tampoco revela nada distinto.
        }

        var user = await users.GetByEmailAsync(email, cancellationToken);
        if (user is null || !user.IsActive || !hasher.Verify(user.PasswordHash, command.Password))
            throw new InvalidCredentialsException();

        var token = tokens.Issue(user);
        return new LoginResultDto(token.Token, token.ExpiresAt, user.Name);
    }
}
