using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu(menuName = "Tiles/Wood-Aware Wall Rule Tile")]
public class WoodAwareWallRuleTile : RuleTile<WoodAwareWallRuleTile.Neighbor>
{
    [SerializeField] private TileBase woodFloor = null;

    public class Neighbor : RuleTile.TilingRule.Neighbor
    {
        public const int WoodFloor = 3;
        public const int NotWoodFloor = 4;
    }

    public override bool RuleMatch(int neighbor, TileBase other)
    {
        if (other is RuleOverrideTile ruleOverride)
        {
            other = ruleOverride.m_InstanceTile;
        }

        if (neighbor == Neighbor.WoodFloor)
        {
            return woodFloor != null && other == woodFloor;
        }

        if (neighbor == Neighbor.NotWoodFloor)
        {
            return woodFloor != null && other != woodFloor;
        }

        return base.RuleMatch(neighbor, other);
    }
}
