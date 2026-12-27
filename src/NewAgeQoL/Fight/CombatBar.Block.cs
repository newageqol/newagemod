using System;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class CombatBar
    {
        private const int BlockSlot = 4;
        private static readonly TargetBody[] BlockOthers = { TargetBody.Body, TargetBody.LeftHand, TargetBody.RightHand, TargetBody.Legs };
        private static readonly System.Random BlockDice = new System.Random();
        private static readonly Color BlockDim = new Color(0.5f, 0.5f, 0.5f, 0.45f);
        private static Sprite _blockFace;

        private static void BlockState()
        {
            var go = Extra[BlockSlot];
            if (go == null) return;
            var press = go.GetComponent<Button>();
            if (press == null) return;
            var colors = press.colors;
            if (colors.disabledColor != BlockDim)
            {
                colors.disabledColor = BlockDim;
                press.colors = colors;
            }
            bool ready = BlockReady(out _);
            if (press.interactable != ready) press.interactable = ready;
        }

        private static bool BlockReady(out string why)
        {
            why = null;
            var cd = GameState.Combat();
            var me = cd != null ? cd.MyCharacter : null;
            if (cd == null || me == null) { why = "no fight"; return false; }
            if (cd.RoundType != RoundType.COMBAT_ROUND) { why = "not a combat phase"; return false; }
            if (me.Dead) { why = "I am dead"; return false; }
            string locked = Strike.Locked();
            if (locked != null) { why = locked; return false; }
            var units = cd.TimeUnitsManager;
            if (units == null) { why = "no action points"; return false; }
            int cost = units.IsShiledMaster(me.LeftHandWeapon) || units.IsShiledMaster(me.RightHandWeapon) ? 1 : 2;
            if (units.ActionTimeUnits < cost) { why = "not enough action points"; return false; }
            return true;
        }

        private static void Block()
        {
            try
            {
                string why;
                if (!BlockReady(out why)) { Journal.Trace("[block] not blocking: " + why); return; }
                var cd = GameState.Combat();
                var me = cd.MyCharacter;
                var units = cd.TimeUnitsManager;
                bool shieldLeft = units.IsShiledMaster(me.LeftHandWeapon);
                bool shieldRight = units.IsShiledMaster(me.RightHandWeapon);
                int cost = shieldLeft || shieldRight ? 1 : 2;
                int count = units.ActionTimeUnits >= cost * 2 ? 2 : 1;
                int headHand = shieldLeft || !shieldRight ? 1 : 2;
                int otherHand = count == 2 && (headHand == 1 ? !shieldLeft : !shieldRight) ? (headHand == 1 ? 2 : 1) : headHand;
                var other = BlockOthers[BlockDice.Next(BlockOthers.Length)];

                var request = new CombatRequest(cd.RoundNum);
                request.AddBlock(headHand, TargetBody.Head);
                if (count == 2) request.AddBlock(otherHand, other);
                NetworkConnection.Instance.SendRequest(request);
                Strike.Quiet();
                Journal.Trace("[block] round " + cd.RoundNum + ": head (hand " + headHand + ")" + (count == 2 ? " and " + other + " (hand " + otherHand + ")" : ", only one block affordable") + ", action points " + units.ActionTimeUnits);
            }
            catch (Exception e) { Journal.Warn("[block] send: " + e.Message); }
        }

        private static Sprite BlockFace()
        {
            if (_blockFace != null && _blockFace.texture != null) return _blockFace;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var steel = new Color32(196, 210, 226, 255);
            var rim = new Color32(110, 128, 150, 255);
            var clear = new Color32(0, 0, 0, 0);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f;
                    float v = 1f - (y + 0.5f) / n;
                    float half = v < 0.08f ? 0f : v < 0.5f ? 0.82f : 0.82f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((v - 0.5f) / 0.48f, 2f)));
                    float edge = half - Mathf.Abs(u);
                    px[y * n + x] = edge < 0f || v > 0.98f ? clear : edge < 0.12f || v < 0.16f ? rim : steel;
                }
            tex.SetPixels32(px);
            tex.Apply();
            _blockFace = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            return _blockFace;
        }
    }
}
