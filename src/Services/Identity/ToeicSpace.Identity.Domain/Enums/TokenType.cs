namespace ToeicSpace.Identity.Domain.Enums;

public enum TokenType
{
    RefreshToken = 1,
    ResetPassword = 2,
    Activation = 3,
    InitialTemporaryPassword = 4,
    ReissuedTemporaryPassword = 5,
    FirstLogin = 6
}