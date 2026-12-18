namespace CleanArchitecture.Application.Common.Exceptions;

public class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException() : base() { }

    /// <summary>
    /// Con mensaje, porque los endpoints lo muestran en el detail del 403. Sin este ctor,
    /// quien explicaba POR QUE no tenia permiso no tenia donde poner la explicacion y
    /// terminaba tirando un Exception pelado, que el handler global no sabe mapear.
    /// </summary>
    public ForbiddenAccessException(string message) : base(message) { }
}
