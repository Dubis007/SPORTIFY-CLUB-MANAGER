namespace Sportify.Application.Exceptions;

/// <summary>
/// El usuario tiene sesión, pero la operación recae sobre un recurso ajeno (por ejemplo, la membresía o el pago
/// de otro miembro). GlobalExceptionHandler la responde con 403: un 401 hace que el frontend cierre la sesión.
/// </summary>
public sealed class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException(string message) : base(message)
    {
    }
}
