
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Rook;

public static class RuntimeContentGuard
{
    public static bool IsPresetValid(
        MongoId key,
        Preset preset,
        Func<MongoId, bool> templateExists,
        out string reason)
    {
        if (key != preset.Id ||
            preset.Items is null ||
            preset.Items.Count == 0 ||
            preset.Items[0].Id != preset.Parent)
        {
            reason = "Invalid preset ID or root item";
            return false;
        }

        var ids = preset.Items
            .Select(item => item.Id)
            .ToHashSet();

        if (ids.Count != preset.Items.Count)
        {
            reason = "Duplicate item ID";
            return false;
        }

        var children = preset.Items
            .Skip(1)
            .ToLookup(item => item.ParentId, StringComparer.Ordinal);

        var visited = new HashSet<MongoId>();
        var stack = new Stack<Item>();

        stack.Push(preset.Items[0]);

        while (stack.TryPop(out var item))
        {
            if (!visited.Add(item.Id))
            {
                reason = "Cyclic item tree";
                return false;
            }

            if (!templateExists(item.Template))
            {
                reason = $"Missing template: {item.Template}";
                return false;
            }

            foreach (var child in children[item.Id.ToString()])
            {
                stack.Push(child);
            }
        }

        if (visited.Count != ids.Count)
        {
            reason = "Detached item tree";
            return false;
        }

        reason = string.Empty;
        return true;
    }
   public static TraderAssort FilterAssort(
        TraderAssort source,
        Func<MongoId, bool> templateExists,
        Action<string> warn)
    {
        ArgumentNullException.ThrowIfNull(source);

        var itemById = source.Items.ToDictionary(item => item.Id);
        var roots = source.Items
            .Where(item => item.ParentId == "hideout")
            .ToArray();

        var rootIds = roots.Select(item => item.Id).ToHashSet();

        if (!rootIds.SetEquals(source.BarterScheme.Keys) ||
            !rootIds.SetEquals(source.LoyalLevelItems.Keys))
        {
            throw new InvalidDataException(
                "Rook assort root, price and loyalty IDs must match.");
        }

        var children = source.Items
            .Where(item => item.ParentId != null &&
                           item.ParentId != "hideout")
            .ToLookup(item => item.ParentId!, StringComparer.Ordinal);

        var allVisited = new HashSet<MongoId>();
        var allowedItems = new HashSet<MongoId>();
        var allowedRoots = new HashSet<MongoId>();

        foreach (var root in roots)
        {
            var stack = new Stack<Item>();
            var family = new List<Item>();

            stack.Push(root);

            while (stack.Count != 0)
            {
                var item = stack.Pop();

                if (!allVisited.Add(item.Id))
                {
                    throw new InvalidDataException(
                        $"Rook assort contains a repeated/cyclic item {item.Id}.");
                }

                family.Add(item);

                foreach (var child in children[item.Id.ToString()])
                {
                    stack.Push(child);
                }
            }

            var barter = source.BarterScheme[root.Id];

            if (barter.Count == 0 ||
                barter.Any(option => option.Count == 0))
            {
                throw new InvalidDataException(
                    $"Rook offer {root.Id} has an empty barter scheme.");
            }

            var missing = family
                .Select(item => item.Template)
                .Concat(barter.SelectMany(option => option)
                    .Select(price => price.Template))
                .Distinct()
                .Where(tpl => !templateExists(tpl))
                .ToArray();

            if (missing.Length != 0)
            {
                warn($"[Rook] Holding complete offer {root.Id}; missing template(s): {string.Join(", ", missing)}.");
                continue;
            }

            allowedRoots.Add(root.Id);
            allowedItems.UnionWith(family.Select(item => item.Id));
        }

        if (allVisited.Count != itemById.Count)
        {
            throw new InvalidDataException(
                "Rook assort contains detached or cyclic item entries.");
        }

        return source with
        {
            Items = source.Items
                .Where(item => allowedItems.Contains(item.Id))
                .ToList(),

            BarterScheme = source.BarterScheme
                .Where(kv => allowedRoots.Contains(kv.Key))
                .ToDictionary(),

            LoyalLevelItems = source.LoyalLevelItems
                .Where(kv => allowedRoots.Contains(kv.Key))
                .ToDictionary()
        };
    }
}
