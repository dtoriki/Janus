using Janus.Budget.Contracts;

namespace Janus.Api.Services;

// Загрузка выписки заканчивается либо итогом, либо отказом. При отказе ничего не изменяется.
internal readonly union ImportOutcome(ImportResult, ImportRefusal);
