namespace Application.Auth;

/// <summary>Thrown when a blocked user tries to sign in (migration 0012). The Api layer turns it into
/// a redirect back to the login page with an explanatory flag.</summary>
public sealed class UserBlockedException() : Exception("This user is blocked.");
