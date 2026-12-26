using System.Reflection;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Rook;

[Injectable(TypePriority = OnLoadOrder.PresetCallbacks - 1)]
public class RookPresetLocaleLoader(
    ModHelper modHelper,
    TemplateTable templateTable,
    GlobalTable globalTable,
    LocaleTable localeTable,
    ISptLogger<RookPresetLocaleLoader> logger
) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var path = modHelper.GetAbsolutePathToModFolder(
            Assembly.GetExecutingAssembly());

        var source = modHelper.GetJsonDataFromFile<Dictionary<MongoId, Preset>>(
            path, "db/CustomWeaponPresets/rook_presets.json");

        var english = modHelper.GetJsonDataFromFile<Dictionary<string, string>>(
            path, "db/CustomLocales/en.json");

        var turkish = modHelper.GetJsonDataFromFile<Dictionary<string, string>>(
            path, "db/CustomLocales/tr.json");

        var registered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (id, preset) in source)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!RuntimeContentGuard.IsPresetValid(
                id, preset, templateTable.Items.ContainsKey, out var reason))
            {
                logger.Warning($"[Rook] Holding preset {id}: {reason}.");
                continue;
            }

            if (!globalTable.ItemPresets.TryAdd(id, preset))
            {
                logger.Warning($"[Rook] Preset ID {id} already exists; Rook preset was not registered.");
                continue;
            }

            registered.Add(id.ToString());
        }

        foreach (var (language, lazyLocale) in localeTable.Global)
        {
            var entries = new Dictionary<string, string>(
                english, StringComparer.OrdinalIgnoreCase);

            if (string.Equals(language, "tr", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var (key, value) in turkish)
                {
                    entries[key] = value;
                }
            }

            var accepted = entries
                .Where(kv => registered.Contains(kv.Key.Split(' ', 2)[0]))
                .ToArray();

            lazyLocale.AddTransformer(data =>
            {
                if (data is null)
                    return data;

                foreach (var (key, value) in accepted)
                {
                    data.TryAdd(key, value);
                }

                return data;
            });
        }

        logger.Info($"[Rook] Registered {registered.Count}/{source.Count} native weapon presets.");

        return Task.CompletedTask;
    }
}