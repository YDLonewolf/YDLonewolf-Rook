using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Utils;
using System.Reflection;
using Path = System.IO.Path;

namespace Rook;

/// <summary>
/// Feel free to use this as a base for your mod
/// This line tells the class to load right after "TraderRegistration" occurs, we do this to ensure the trader is loaded and ready before profiles are
/// </summary>
[Injectable(TypePriority = OnLoadOrder.TraderRegistration + 1)]
public class AddTraderWithAssortJson(
    ModHelper modHelper,
    ImageRouter imageRouter,
    TraderConfig traderConfig,
    RagfairConfig ragfairConfig,
    TimeUtil timeUtil,
    TemplateTable templateTable,
ISptLogger<AddTraderWithAssortJson> logger,
    AddCustomTraderHelper addCustomTraderHelper // This is a custom class we add for this mod, we made it injectable so it can be accessed like other classes here
)
    : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        // A path to the mods files we use below
        var pathToMod = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());

        // A relative path to the trader icon to show
        var traderImagePath = Path.Combine(pathToMod, "data/avatar.jpg");

        // The base json containing trader settings we will add to the server
        var traderBase = modHelper.GetJsonDataFromFile<TraderBase>(pathToMod, "data/base.json");
        var originalAssort = modHelper.GetJsonDataFromFile<TraderAssort>(
    pathToMod, "data/assort.json");

        var assort = RuntimeContentGuard.FilterAssort(
            originalAssort,
            templateTable.Items.ContainsKey,
            message => logger.Warning(message));

        logger.Info($"[Rook] Active offers: {assort.BarterScheme.Count}/{originalAssort.BarterScheme.Count}.");

        // Create a helper class and use it to register our traders image/icon + set its stock refresh time
        var avatar = traderBase.Avatar
    ?? throw new InvalidOperationException("Trader avatar path is missing");

        imageRouter.AddRoute(avatar.Replace(".jpg", ""), traderImagePath);
        addCustomTraderHelper.SetTraderUpdateTime(traderConfig, traderBase, timeUtil.GetHoursAsSeconds(1), timeUtil.GetHoursAsSeconds(2));

        // Add our trader to the config file, this lets it be seen by the flea market
        ragfairConfig.Traders.TryAdd(traderBase.Id, true);

        // Add our trader (with no items yet) to the server database
        // An 'assort' is the term used to describe the offers a trader sells, it has 3 parts to an assort
        // 1: The item
        // 2: The barter scheme, cost of the item (money or barter)
        // 3: The Loyalty level, what rep level is required to buy the item from trader
        addCustomTraderHelper.AddTraderWithEmptyAssortToDb(traderBase);

        // Add localisation text for our trader to the database so it shows to people playing in different languages
        addCustomTraderHelper.AddTraderToLocales(traderBase, "Rook", "Former Black Division operative and Contract Wars veteran. After piecing together enough of TerraGroup's operations in Norvinsk to know he was expendable, Rook disappeared and built an independent supply network, moving weapons and equipment to PMCs looking for a way out of T*****.");

        // Get the assort data from JSON
       

        // Save the data we loaded above into the trader we've made
        addCustomTraderHelper.OverwriteTraderAssort(traderBase.Id, assort);

        // Send back a success to the server to say our trader is good to go
        return Task.CompletedTask;
    }
}