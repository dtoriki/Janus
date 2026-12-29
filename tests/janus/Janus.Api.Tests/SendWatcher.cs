using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Janus.Api.Tests;

/*
 * Замечает ответы, которые начали уходить клиенту раньше, чем прочитаны данные из базы. Медленный клиент задержал бы такой ответ
 * вместе с соединением.
 */
internal sealed class SendWatcher : IStartupFilter
{
    private readonly SingleReaderInterceptor _readers;
    private volatile bool _hasSentWhileReading;

    // Истина, если хотя бы одна часть ответа отправлена при открытом чтении из базы.
    public bool HasSentWhileReading => _hasSentWhileReading;

    public SendWatcher(SingleReaderInterceptor readers)
    {
        _readers = readers;
    }

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return application =>
        {
            application.Use(async (context, proceed) =>
            {
                Stream body = context.Response.Body;
                await using WatchedStream watched = new(body, Check);
                context.Response.Body = watched;
                try
                {
                    await proceed(context);
                }
                finally
                {
                    context.Response.Body = body;
                }
            });
            next(application);
        };
    }

    private void Check()
    {
        _hasSentWhileReading |= _readers.HasOpenReaders;
    }
}
