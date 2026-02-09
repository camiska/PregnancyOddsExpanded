using StardewModdingAPI;
using PregnancyOddsExpanded.Integration;

namespace PregnancyOddsExpanded;

internal sealed class IntegrationManager : ModManagerBase
{
    internal IntegrationManager(ModEntry mod)
        : base(mod)
    {
    }

    internal IPlannedParenthoodAPI? PlannedParenthoodApi { get; private set; }
    internal IFreeLoveAPI? FreeLoveApi { get; private set; }
    internal IPolyamorySweetLoveAPI? PolyamorySweetLoveApi { get; private set; }
    internal IChildrenTweaksAPI? ChildrenTweaksApi { get; private set; }
    internal IGenericModConfigMenuApi? GmcmApi { get; private set; }
    internal IHaveMoreKidsAPI? HaveMoreKidsApi { get; private set; }

    internal void InitializeIntegrations()
    {
        if (Mod.Pregnancy.HasPlannedParenthood)
            PlannedParenthoodApi = Helper.ModRegistry.GetApi<IPlannedParenthoodAPI>("aedenthorn.PlannedParenthood");

        if (Mod.Pregnancy.HasFreeLove)
            FreeLoveApi = Helper.ModRegistry.GetApi<IFreeLoveAPI>("aedenthorn.FreeLove");

        if (Mod.Pregnancy.HasPolyamorySweetLove)
            PolyamorySweetLoveApi =
                Helper.ModRegistry.GetApi<IPolyamorySweetLoveAPI>("ApryllForever.PolyamorySweetLove");

        if (Mod.Pregnancy.HasHaveMoreKids)
        {
            HaveMoreKidsApi = Helper.ModRegistry.GetApi<IHaveMoreKidsAPI>("mushymato.HaveMoreKids");
            if (HaveMoreKidsApi != null)
                Mod.Pregnancy.RegisterHaveMoreKidsIntegration();
        }

        GmcmApi = Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
    }
}
