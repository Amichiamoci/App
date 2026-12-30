namespace Amichiamoci.App.Models;

/// <summary>The normalized address and the credential for reading that user's data from the Staff API.</summary>
public sealed record StaffApiLogin(string Email, string Session);

public sealed record Acknowledgment(bool Ok);
