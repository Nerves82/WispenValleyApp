using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace WispinValley.ViewModels;

public partial class RulesViewModel : ObservableObject
{
    public string RulesText { get; } = """
        WISPIN VALLEY

        Place Origin cards on the board, grow them, and modify with Rain, Wind, Sun, and Ice.

        HOW TO WIN
        When all board spaces are claimed, highest total Durability wins.
        • Subtract Decay Tokens from each card's Durability.
        • Frozen River Legs subtract the Freeze card's Disability from scoring.

        SETUP
        • Shuffle your deck. Draw 5 from the bottom.
        • Each player may mulligan once (redraw 5 from the deck bottom).
        • Both players use the same origin mix: Sapling, Fire, River Source, River Leg, and Ice.

        TURN PHASES
        1. Decay — Remove 1 Decay Token from each of your decaying cards; destroy at 0.
        2. Grow — Play offspring from your hand as grown cards (no decay). Each must match an origin already on the field and be placed on a valid grow space.
        3. Conjure — Up to 2 actions: play a level 1 origin (Sapling, Fire, River Source, or Ice), upgrade fielded cards, drag modifiers onto opponent cards to damage, trade/draw, remove own card.
           Higher-tier origins only exist on the board via upgrade. Origins conjured here get 4 Decay Tokens.
        4. Rejuvenate — Draw 3 from deck bottom. A popup shows all 3; select which to keep (up to hand limit of 5) and confirm. Unselected cards are discarded.

        ORIGIN LINES
        Forest: Sapling → Mother Tree → Tree of Life
        Flame: Fire → Inferno → Raging Inferno
        River: River Source → Raging River Source (+ River Legs)
        Freeze: Ice → Glacier → Polar Ice Sheet

        UPGRADE COSTS (examples)
        Sapling + Rain → Mother Tree
        Mother Tree + Rain + 2 Sun → Tree of Life
        Fire + Wind → Inferno
        Inferno + Wind + 2 Sun → Raging Inferno
        River Source + 2 Rain → Raging River
        Ice + Wind → Glacier

        DAMAGE TO START DECAY
        Fire: 1 Rain | Inferno: 3 Rain | Raging Inferno: 5 Rain | Ice: 1 Sun | Glacier: 2 Sun
        Sapling: 1 Wind | Mother Tree: 2 Wind

        GROW SPAWNS (from hand, grown)
        Inferno → Fire | Raging Inferno → up to 2 Fire
        Mother Tree → Sapling | Tree of Life → up to 2 Saplings
        River Source → River Leg | Raging River → up to 2 River Legs
        Glacier → Ice beside your river | Polar Ice → Ice beside Polar Ice

        MODIFIERS
        Rain — upgrades Forest/River, decays Flame, floods rivers
        Wind — upgrades Fire/Ice, damages Forest
        Sun — melts Ice, upgrades Inferno/Mother Tree, dries rivers
        Ice — freezes adjacent River Legs (scoring penalty while frozen)
        """;

    [RelayCommand]
    private async Task BackAsync()
    {
        await Shell.Current.GoToAsync("..");
    }
}
