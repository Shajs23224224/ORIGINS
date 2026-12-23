using Terraria.ID;

namespace Origins.Core;

// These are *item* IDs, not armor texture indices.
internal static class AlienVanity
{
    public const int First=10; // head/body/legs in the SOCIAL (not functional) armor row
    public static readonly int[] Items=[ItemID.SpaceCreatureMask,ItemID.SpaceCreatureShirt,ItemID.SpaceCreaturePants];
    public static bool IsPiece(int id)=>id is ItemID.SpaceCreatureMask or ItemID.SpaceCreatureShirt or ItemID.SpaceCreaturePants;
    public static int Expected(int armorIndex)=>armorIndex>=First&&armorIndex<First+Items.Length?Items[armorIndex-First]:0;
    public static bool Exact(int expected,int actual,int stack,int prefix)=>expected>0&&actual==expected&&stack==1&&prefix==0;
}
