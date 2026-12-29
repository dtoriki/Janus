/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс JanusVersion.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Подпись содержит версию переданной сборки.
 * 2. Без сборки подписи в разметке нет.
 */

using System.Reflection;
using System.Reflection.Emit;
using Janus.Mud.Components;

namespace Janus.Mud.Tests;

public partial class JanusVersionTests
{
    /*
     * Этот тест проверяет, что подпись содержит все четыре части версии,
     * при условии что сборка задана.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task JanusVersion_RendersAssemblyVersion_WhenAssemblyIsSet()
    {
        // Arrange
        await using ComponentRenderer renderer = new();
        AssemblyName name = new("Janus.Sample") { Version = new Version(1, 2, 37, 5363) };
        Dictionary<string, object?> parameters = new()
        {
            [nameof(JanusVersion.Assembly)] = AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run),
        };

        // Act
        string html = await renderer.RenderAsync<JanusVersion>(parameters);

        // Assert
        Assert.Contains(">Janus 1.2.37.5363</div>", html);
    }

    /*
     * Этот тест проверяет, что компонент ничего не выводит, если сборка не задана.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task JanusVersion_RendersNothing_WhenAssemblyIsNotSet()
    {
        // Arrange
        await using ComponentRenderer renderer = new();

        // Act
        string html = await renderer.RenderAsync<JanusVersion>([]);

        // Assert
        Assert.DoesNotContain("janus-version", html);
    }
}
