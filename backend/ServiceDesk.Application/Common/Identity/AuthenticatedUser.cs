namespace ServiceDesk.Application.Common.Identity;

public enum UserRole { Client, Agent }

public sealed record AuthenticatedUser(long Id, UserRole Role);
