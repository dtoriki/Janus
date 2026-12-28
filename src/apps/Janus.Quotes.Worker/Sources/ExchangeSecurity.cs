using Janus.Budget.Contracts;

namespace Janus.Quotes.Worker.Sources;

// Бумага, которая торгуется на бирже.
internal sealed record ExchangeSecurity(string Code, SecurityKind Kind, string Name, string FullName, string? Isin);
