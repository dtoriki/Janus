namespace Janus.Api.Services;

// Причина, по которой выписка не загружена. TextKey — ключ текста из ApiTexts.
internal sealed record ImportRefusal(string TextKey);
