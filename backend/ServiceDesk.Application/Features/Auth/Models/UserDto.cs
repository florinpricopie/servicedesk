namespace ServiceDesk.Application.Features.Auth.Models;

public sealed record UserDto(long Id, string Name, string Email, string Role, int Credits);
