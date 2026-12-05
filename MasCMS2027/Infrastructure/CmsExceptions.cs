namespace MasCMS2027.Infrastructure;

/// <summary>Eingabe ungültig. Die Meldung wird in der Oberfläche angezeigt.</summary>
public sealed class CmsValidationException(string message) : Exception(message);

/// <summary>Jemand anderes hat zwischenzeitlich gespeichert (HTTP 409).</summary>
public sealed class CmsConflictException(string message) : Exception(message);
