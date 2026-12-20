namespace ApexPost.Branch.Services;

/// <summary>The kinds of failure a screen has to handle (the API's status codes, plus "no connection").</summary>
public enum DataErrorKind
{
    Validation,          // 400
    InvalidCredentials,  // 401 on sign-in
    SessionExpired,      // 401 on any other call
    Forbidden,           // 403
    NotFound,            // 404
    Conflict,            // 409
    TooManyRequests,     // 429
    Network,             // no answer
    Server               // anything else
}

/// <summary>
/// A failed data call, already turned into a message the user can understand. Validation errors carry the API's
/// field errors (keys in lower case, e.g. "weightkg") so the form can show each one next to its field.
/// </summary>
public sealed class DataServiceException : Exception
{
    private static readonly IReadOnlyDictionary<string, string[]> NoFieldErrors = new Dictionary<string, string[]>();

    public DataServiceException(DataErrorKind kind, string message, IReadOnlyDictionary<string, string[]>? fieldErrors = null, Exception? inner = null)
        : base(message, inner)
    {
        Kind = kind;
        FieldErrors = fieldErrors ?? NoFieldErrors;
    }

    public DataServiceException()
        : this(DataErrorKind.Server, "The request failed.")
    {
    }

    public DataServiceException(string message)
        : this(DataErrorKind.Server, message)
    {
    }

    public DataServiceException(string message, Exception inner)
        : this(DataErrorKind.Server, message, null, inner)
    {
    }

    public DataErrorKind Kind { get; }

    public IReadOnlyDictionary<string, string[]> FieldErrors { get; }

    public static class Messages
    {
        public const string Validation = "Some values are not valid. Check the messages next to the fields.";
        public const string InvalidCredentials = "The user name or password is incorrect.";
        public const string SessionExpired = "Session expired. Please sign in again.";
        public const string Forbidden = "You don't have permission to do this.";
        public const string NotFound = "Shipment not found.";
        public const string Conflict = "This change conflicts with the shipment's current state.";
        public const string TooManyRequests = "Too many attempts. Wait a minute and try again.";
        public const string Network = "Can't reach the server. Check that the ApexPost API is running, then retry.";
    }
}
