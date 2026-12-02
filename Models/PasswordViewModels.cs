namespace ClubGear.Models;

public sealed record ResetPasswordViewModel(string Email, string Token);

public sealed record ChangePasswordViewModel(bool HasPassword);
