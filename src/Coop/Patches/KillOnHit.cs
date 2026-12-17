using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using BattleTech;
using BattleTech.Network.Server;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// CHEATS > KILL ON HIT (owner, 2026-12-12; MOD7-T38: "a toggle that says 'Kill On Hit' which means the next enemy that
    /// takes damage from a players mech immediately dies by detonating their head and killing their pilot"). While it is on,
    /// every enemy a players' Mech hits dies when that attack ends: a Mech loses its head and its pilot, a vehicle or turret
    /// is destroyed. It replaced NEXT ATTACK FATAL.
    ///
    /// Co-op: every game plays a battle's orders out itself, so every game kills the same units at the end of the same
    /// attack. The host's switch goes to the guests as "ccoop|kill|v1|on" / "off" (and to a friend who joins while it is on).
    /// Host only to switch (CoopRules.CanWinMission).
    /// </summary>
    internal static class KillOnHit
    {
        internal const string OnMessage = CoopRules.SyncPrefix + "kill|v1|on";
        internal const string OffMessage = CoopRules.SyncPrefix + "kill|v1|off";

        /// <summary>The switch: on, every enemy a players' Mech hits dies.</summary>
        internal static volatile bool On;

        static CombatGameState _hooked;
        static readonly Dictionary<int, HashSet<string>> HitBySequence = new Dictionary<int, HashSet<string>>();
        // Who fired each attack, from its hits: UCU's AttackDirector removes the sequence in its own OnAttackSequenceEnd,
        // which always runs before this one, so the sequence can't be looked up at the end (KILL ON HIT killed nothing).
        static readonly Dictionary<int, string> AttackerBySequence = new Dictionary<int, string>();

        // The switch waiting for a moment with no attack playing (owner, 2026-12-17, MOD7-T103): -1 nothing, 0 off, 1 on.
        // Each game plays attacks out on its own clock; flipped in the middle of one, one game recorded the hits and another
        // didn't, and a target died in one game only. So every game, the host's too, flips it between attacks.
        static volatile int _wanted = -1;

        /// <summary>Host: flip the switch here and on every guest (between attacks, Tick).</summary>
        internal static void Toggle(CombatGameState combat)
        {
            try
            {
                if (combat == null) return;
                if (!WinMission.Allowed(combat)) { CoopHelp.Show("KILL ON HIT", "In a co-op battle only the host can use the cheats."); return; }
                Hook(combat);
                bool now = _wanted == -1 ? On : _wanted == 1;
                _wanted = now ? 0 : 1;
                Log.Info("kill on hit " + (now ? "off" : "on") + " once no attack is playing");
            }
            catch (Exception e) { Log.Error("could not switch KILL ON HIT", e); }
        }

        static bool AttackPlaying(CombatGameState combat) => combat.AttackDirector != null && combat.AttackDirector.IsAnyAttackSequenceActive;

        /// <summary>Host: tell every guest (or one new one) where the switch is.</summary>
        internal static void SendState(BattleTech.Network.Server.Sessions.NetworkSession only = null)
        {
            CampaignSessionHost host = CampaignSessionHost.Active;
            if (host == null) return;
            string payload = On ? OnMessage : OffMessage;
            if (only != null) { CoopSync.Send(only, payload); return; }
            foreach (var s in FixedLanceSplitPatch.Clients(host)) CoopSync.Send(s, payload);
        }

        /// <summary>Guest (any thread): true if the payload was ours.</summary>
        internal static bool Receive(string payload)
        {
            if (payload == OnMessage) { _wanted = 1; return true; } // flipped between attacks (Tick)
            if (payload == OffMessage) { _wanted = 0; return true; }
            return false;
        }

        /// <summary>Every frame: keeps the listeners on this battle; off once the battle is over, on every game. The host
        /// sends nothing then, so a guest that kept it on would kill what the host's game doesn't in the next battle (out of
        /// step); a guest joining mid-battle gets the switch again from the host's welcome.</summary>
        internal static void Tick(CombatGameState combat)
        {
            if (combat == null) { if (_hooked != null) { _hooked = null; HitBySequence.Clear(); AttackerBySequence.Clear(); On = false; _wanted = -1; } return; }
            Hook(combat);
            int wanted = _wanted;
            if (wanted != -1 && !AttackPlaying(combat))
            {
                _wanted = -1;
                On = wanted == 1;
                bool hosting = CampaignSessionHost.Active != null;
                if (hosting) SendState();
                Log.Info("kill on hit " + (On ? "on" : "off") + (hosting ? "" : " (the host)"));
            }
        }

        static void Hook(CombatGameState combat)
        {
            if (_hooked == combat || combat?.MessageCenter == null) return;
            _hooked = combat;
            HitBySequence.Clear();
            AttackerBySequence.Clear();
            // The MessageCenter outlives a battle (the game's own, as CombatFeed's listeners find): take off last battle's
            // listeners first, or each battle adds another pair.
            MessageCenter mc = combat.MessageCenter;
            mc.RemoveSubscriber(MessageCenterMessageType.OnAttackSequenceResolveDamage, OnResolve);
            mc.AddSubscriber(MessageCenterMessageType.OnAttackSequenceResolveDamage, OnResolve);
            mc.RemoveSubscriber(MessageCenterMessageType.OnAttackSequenceEnd, OnSequenceEnd);
            mc.AddSubscriber(MessageCenterMessageType.OnAttackSequenceEnd, OnSequenceEnd);
        }


        // Each hit: remember who took it (the chosen target, or another unit a stray shot struck).
        static void OnResolve(MessageCenterMessage message)
        {
            try
            {
                if (!On || !(message is AttackSequenceResolveDamageMessage m)) return;
                WeaponHitInfo info = m.hitInfo;
                if (info.hitLocations == null) return;
                if (!HitBySequence.TryGetValue(info.attackSequenceId, out var hit)) HitBySequence[info.attackSequenceId] = hit = new HashSet<string>();
                if (!string.IsNullOrEmpty(info.attackerId)) AttackerBySequence[info.attackSequenceId] = info.attackerId;
                for (int i = 0; i < info.hitLocations.Length; i++)
                {
                    // As UCU's WeaponHitInfo.ShotTargetId: 0 is a miss, 65536 a stray shot that struck secondaryTargetIds[i],
                    // anything else a hit on the chosen target.
                    int location = info.hitLocations[i];
                    if (location == 0) continue;
                    string struck = location == 65536
                        ? (info.secondaryTargetIds != null && i < info.secondaryTargetIds.Length ? info.secondaryTargetIds[i] : null)
                        : info.targetId;
                    if (!string.IsNullOrEmpty(struck)) hit.Add(struck);
                }
            }
            catch (Exception e) { Log.Error("kill on hit: could not read a hit", e); }
        }

        // The attack is over: every enemy a players' Mech hit dies.
        static void OnSequenceEnd(MessageCenterMessage message)
        {
            try
            {
                if (!(message is AttackSequenceEndMessage m) || _hooked == null) return;
                if (!HitBySequence.TryGetValue(m.sequenceId, out var hit)) return;
                HitBySequence.Remove(m.sequenceId);
                AttackerBySequence.TryGetValue(m.sequenceId, out string attackerId);
                AttackerBySequence.Remove(m.sequenceId);
                if (!On) return;
                CombatGameState combat = _hooked;
                AbstractActor attacker = attackerId == null ? null : combat.FindActorByGUID(attackerId);
                if (attacker == null || attacker.team != combat.LocalPlayerTeam || attacker.UnitType != UnitType.Mech) return; // a players' Mech
                foreach (string guid in hit)
                {
                    if (!(combat.FindCombatantByGUID(guid) is AbstractActor target) || target.IsDead || target.IsFlaggedForDeath) continue;
                    if (target.team == null || !combat.HostilityMatrix.IsLocalPlayerEnemy(target.team)) continue;
                    Kill(target);
                    Log.Info("kill on hit: " + attacker.DisplayName + " killed " + target.DisplayName);
                }
            }
            catch (Exception e) { Log.Error("kill on hit failed for an attack; the battle carries on", e); }
        }

        static void Kill(AbstractActor a)
        {
            CombatGameState combat = a.Combat;
            if (a is Mech mech)
            {
                // The head goes (its armour and structure to nothing), then the pilot, as when a head is shot off.
                mech.StatCollection.Set<float>(mech.GetStringForArmorLocation(ArmorLocation.Head), 0f);
                mech.StatCollection.Set<float>(mech.GetStringForStructureLocation(ChassisLocations.Head), 0f);
                mech.GetPilot()?.KillPilot(combat.Constants, "", -1, DamageType.Unknown, null, null);
                mech.FlagForDeath("Kill On Hit", DeathMethod.HeadDestruction, DamageType.Unknown, 1, -1, "", true);
            }
            else a.FlagForDeath("Kill On Hit", DeathMethod.VehicleLocationDestroyed, DamageType.Unknown, 1, -1, "", true);
            a.HandleDeath("");
        }
    }
}

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// CHEATS > RESTOCK ALL AMMO (owner, 2026-12-12; MOD7-T36): every ammo bin and every weapon's own ammo of the players'
    /// Mechs in this battle is filled back up. Co-op: every game plays the battle out itself, so the host restocks and sends
    /// "ccoop|ammo|v1|restock"; each guest restocks the same units. Host only to use (CoopRules.CanWinMission).
    /// </summary>
    internal static class RestockAmmo
    {
        internal const string Message = CoopRules.SyncPrefix + "ammo|v1|restock";
        static volatile bool _pending;      // guest: the host restocked
        static volatile bool _hostPending;  // host: restock, then tell the guests

        internal static bool Run(CombatGameState combat)
        {
            try
            {
                if (combat == null) return false;
                if (!WinMission.Allowed(combat)) { CoopHelp.Show("RESTOCK ALL AMMO", "In a co-op battle only the host can use the cheats."); return false; }
                // Between attacks, on every game (MOD7-T103): restocked in the middle of one, one game fired a weapon group
                // the other had no ammo for.
                _hostPending = true;
                Tick(combat);
                return true;
            }
            catch (Exception e) { Log.Error("RESTOCK ALL AMMO failed; the battle carries on", e); return false; }
        }

        /// <summary>Guest (any thread): true if the payload was ours; the restock runs on the next frame.</summary>
        internal static bool Receive(string payload)
        {
            if (payload != Message) return false;
            _pending = true;
            return true;
        }

        /// <summary>Every frame in battle: a restock from the host.</summary>
        internal static void Tick(CombatGameState combat)
        {
            if (!_pending && !_hostPending) return;
            if (combat == null) { _pending = _hostPending = false; return; }
            if (combat.AttackDirector != null && combat.AttackDirector.IsAnyAttackSequenceActive) return; // after this attack
            if (_hostPending)
            {
                _hostPending = false;
                try
                {
                    int n = Restock(combat);
                    CampaignSessionHost host = CampaignSessionHost.Active;
                    if (host != null) foreach (var s in FixedLanceSplitPatch.Clients(host)) CoopSync.Send(s, Message);
                    Log.Info("restock all ammo: " + n + " bin(s) and weapon(s) filled");
                }
                catch (Exception e) { Log.Error("RESTOCK ALL AMMO failed; the battle carries on", e); }
            }
            if (_pending)
            {
                _pending = false;
                try { Log.Info("restock all ammo (from the host): " + Restock(combat) + " filled"); }
                catch (Exception e) { Log.Error("could not follow the host's ammo restock", e); }
            }
        }

        static int Restock(CombatGameState combat)
        {
            int n = 0;
            foreach (AbstractActor a in combat.LocalPlayerTeam?.units ?? new System.Collections.Generic.List<AbstractActor>())
            {
                if (a == null || a.IsDead) continue;
                foreach (AmmunitionBox box in a.ammoBoxes)
                {
                    if (box == null || box.CurrentAmmo >= box.AmmoCapacity) continue;
                    box.StatCollection.Set<int>("CurrentAmmo", box.AmmoCapacity);
                    n++;
                }
                foreach (Weapon w in a.Weapons)
                {
                    int cap = w?.weaponDef?.StartingAmmoCapacity ?? 0;
                    if (cap <= 0 || w.InternalAmmo >= cap) continue;
                    w.StatCollection.Set<int>("InternalAmmo", cap);
                    n++;
                }
            }
            return n;
        }
    }
}
