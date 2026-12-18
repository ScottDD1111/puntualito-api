namespace CleanArchitecture.Application.Common.Exceptions;

public class SendEmailException(string message) : Exception(message);
