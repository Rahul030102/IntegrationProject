namespace IntegrationAPI.Services
{
    public static class TokenRequestValidator
    {
        public static (bool IsValid, string Error) Validate(TokenRequest request)
        {
            if (request == null) return (false, "Request body is required.");
            if (string.IsNullOrWhiteSpace(request.Username)) return (false, "Username is required.");
            if (string.IsNullOrWhiteSpace(request.Password)) return (false, "Password is required.");

            // Optional: validate password complexity rules, length, etc.

            return (true, null);
        }
    }
}

