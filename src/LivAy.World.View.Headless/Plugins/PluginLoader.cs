using System.Reflection;
using LivAy.World.Kernel.Plugins;

namespace LivAy.World.View.Headless.Plugins;

/// <summary>
/// plugins/ 폴더의 어셈블리에서 IWorldPlugin 구현을 발견해 로드한다 (기획서 §6.9).
/// Kernel 재컴파일 없이 DLL 교체만으로 설치·제거된다 (성공 기준 5).
///
/// MVP는 공식(1st-party) 어셈블리만 허용한다 — 샌드박싱이 없으므로 사용자 코드는
/// 로드하지 않는다 (ADR-004). Unity(IL2CPP)에서는 동적 로드 대신 사전 참조한
/// 어셈블리를 명시 등록한다.
/// </summary>
public static class PluginLoader
{
    public static IReadOnlyList<IWorldPlugin> DiscoverFromDirectory(string directory)
    {
        var found = new List<IWorldPlugin>();
        if (!Directory.Exists(directory))
            return found;

        // 파일 시스템 순서에 의존하지 않는다 — 정렬 후 로드 (KR-4)
        var files = Directory.GetFiles(directory, "*.dll");
        Array.Sort(files, StringComparer.Ordinal);

        foreach (var file in files)
        {
            Assembly assembly;
            try
            {
                assembly = Assembly.LoadFrom(Path.GetFullPath(file));
            }
            catch (BadImageFormatException)
            {
                continue;   // 네이티브·비관리 DLL은 건너뛴다
            }

            foreach (var type in assembly.GetTypes())
            {
                if (type.IsAbstract || type.IsInterface
                    || !typeof(IWorldPlugin).IsAssignableFrom(type))
                    continue;
                if (type.GetConstructor(Type.EmptyTypes) == null)
                    throw new PluginLoadError("PLUGIN_NO_DEFAULT_CTOR", type.FullName ?? type.Name,
                        "IWorldPlugin 구현에는 기본 생성자가 필요하다");
                found.Add((IWorldPlugin)Activator.CreateInstance(type)!);
            }
        }

        found.Sort((a, b) => string.CompareOrdinal(a.Manifest.Id, b.Manifest.Id));
        return found;
    }
}
