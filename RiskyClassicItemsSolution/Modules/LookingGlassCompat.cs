using ClassicItemsReturns.Equipment;
using ClassicItemsReturns.Items.Common;
using ClassicItemsReturns.Items.Rare;
using ClassicItemsReturns.Items.Uncommon;
using LookingGlass.ItemStatsNameSpace;
using RoR2;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using StatType = LookingGlass.ItemStatsNameSpace.ItemStatsDef.ValueType;
using Units = LookingGlass.ItemStatsNameSpace.ItemStatsDef.MeasurementUnits;

namespace ClassicItemsReturns.Modules
{
    //Stat lines LookingGlass shows under item descriptions. Values follow each item's hook code, not its description.
    //Every method touching LookingGlass types is NoInlining so nothing loads unless LookingGlass is installed.
    internal static class LookingGlassCompat
    {
        internal const string guid = "droppod.lookingglass";

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Init()
        {
            ItemCatalog.availability.CallWhenAvailable(RegisterItemStats);
            EquipmentCatalog.availability.CallWhenAvailable(RegisterEquipmentStats);
        }

        private struct Line
        {
            public string description; public StatType valueType; public Units units;
            public Line(string d, StatType v, Units u) { description = d; valueType = v; units = u; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static ItemStatsDef Create(Line[] lines)
        {
            var def = new ItemStatsDef();
            foreach (var l in lines) { def.descriptions.Add(l.description); def.valueTypes.Add(l.valueType); def.measurementUnits.Add(l.units); }
            return def;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddItem(ItemDef item, Func<int, List<float>> values, params Line[] lines)
        {
            var def = Create(lines); def.calculateValuesFlat = values; Register(item, def);
        }

        //Proc chances LookingGlass should show luck-adjusted.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddChanceItem(ItemDef item, Func<float, int, List<float>> values, params Line[] lines)
        {
            var def = Create(lines); def.hasChance = true; def.calculateValuesNew = (luck, count, proc) => values(luck, count); Register(item, def);
        }

        //master is null in the logbook.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddMasterItem(ItemDef item, Func<CharacterMaster, int, List<float>> values, params Line[] lines)
        {
            var def = Create(lines); def.calculateValues = values; Register(item, def);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddEquipment(EquipmentDef equip, Func<List<float>> values, params Line[] lines)
        {
            if (!equip || equip.equipmentIndex == EquipmentIndex.None) return;
            var def = Create(lines); def.calculateValuesFlat = _ => values();
            ItemDefinitions.allEquipmentDefinitions[(int)equip.equipmentIndex] = def;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Register(ItemDef item, ItemStatsDef def)
        {
            if (!item || item.itemIndex == ItemIndex.None) return;   //disabled or unfinished item
            ItemDefinitions.allItemDefinitions[(int)item.itemIndex] = def;
        }

        //Same rerolls as Util.CheckRoll. chance is 0..1.
        private static float ChanceWithLuck(float chance, float luck)
        {
            chance = Math.Min(chance, 1f);
            int rolls = (int)Math.Ceiling(luck);
            if (rolls > 0) return 1f - (float)Math.Pow(1f - chance, rolls + 1);
            if (rolls < 0) return (float)Math.Pow(chance, -rolls + 1);
            return chance;
        }

        //Regen items scale like vanilla regen: 1 + 0.2 per level.
        private static float LevelFactor(CharacterMaster master)
        {
            CharacterBody body = master ? master.GetBody() : null;
            return body ? 1f + 0.2f * (body.level - 1f) : 1f;
        }

        //Gold items multiply by stages cleared + 1.
        private static int StageGoldMult => Run.instance ? Run.instance.stageClearCount + 1 : 1;

        private static Line Dmg(string d, Units u = Units.Percentage) => new Line(d, StatType.Damage, u);
        private static Line Util(string d, Units u = Units.Percentage) => new Line(d, StatType.Utility, u);
        private static Line Heal(string d, Units u) => new Line(d, StatType.Healing, u);
        private static Line Gold(string d) => new Line(d, StatType.Gold, Units.Money);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterItemStats()
        {
            try
            {
                RegisterCommon();
                RegisterUncommon();
                RegisterRare();
            }
            catch (Exception e)
            {
                ClassicItemsReturnsPlugin.ModLogger.LogError("Failed to register LookingGlass item stats: " + e);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterCommon()
        {
            var blades = ArcaneBlades.Instance;
            AddItem(blades?.ItemDef, c => new List<float> { blades.speedIncrease * c },
                Util("Movement Speed (Teleporter Active): "));

            var root = BitterRoot.Instance;
            if (root != null && root.useAlternateVersion.Value)
                AddMasterItem(root.ItemDef, (m, c) => new List<float> { root.alt_regenIncrease * LevelFactor(m), root.alt_duration + root.alt_durationStack * (c - 1) },
                    Heal("Regen per Kill Stack: ", Units.FlatHealing), Util("Duration: ", Units.Seconds));
            else
                AddItem(root?.ItemDef, c => new List<float> { root.maxHealthMultiplier + root.maxHealthMultiplierStack * (c - 1) },
                    new Line("Max Health: ", StatType.Health, Units.Percentage));

            AddItem(FireShield.Instance?.ItemDef, c => new List<float> { FireShield.blastRadius, FireShield.explosionDamageCoefficient, FireShield.igniteDamageCoefficient * c },
                Util("Radius: ", Units.Meters), Dmg("Explosion Damage: "), Dmg("Burn Damage: "));

            var savings = LifeSavings.Instance;
            AddItem(savings?.ItemDef, c => new List<float> { savings.intervalSeconds, (savings.gold + savings.goldStack * (c - 1)) * StageGoldMult },
                Util("Interval: ", Units.Seconds), Gold("Gold per Interval: "));

            AddItem(MuConstruct.Instance?.ItemDef, c => new List<float> { MuConstructBehavior.healAmount, MuConstructBehavior.initialCooldown / Math.Max(1f, 1f + MuConstructBehavior.cooldownReduction * (c - 1)) },
                Heal("Healing (Teleporter Active): ", Units.PercentHealing), Util("Interval: ", Units.Seconds));

            var vial = MysteriousVial.Instance;
            AddMasterItem(vial?.ItemDef, (m, c) => new List<float> { (vial.regen + vial.regenPerStack * (c - 1)) * LevelFactor(m) },
                Heal("Health Regen: ", Units.FlatHealing));

            var penny = RazorPenny.Instance;
            AddItem(penny?.ItemDef, c => new List<float> { penny.critChance * c * 0.01f, penny.goldOnHit * c * StageGoldMult },
                Dmg("Crit Chance: "), Gold("Gold on Crit: "));

            //Per shrine stack (max 6): flat crit chance, crit damage only from extra items.
            var snake = SnakeEyes.Instance;
            AddItem(snake?.ItemDef, c => new List<float> { snake.critChance * 0.01f, snake.critDamageInitial + snake.critDamageStack * (c - 1) },
                Dmg("Crit Chance per Shrine: "), Dmg("Crit Damage per Shrine: "));

            //The debuff is a fixed 20% (WeakenOnContact.ModifyFinalDamage), not damageBonus.
            var toxin = WeakenOnContact.Instance;
            AddItem(toxin?.ItemDef, c => new List<float> { 0.2f, toxin.duration + toxin.durationPerStack * (c - 1) },
                Dmg("Damage Taken by Enemies: "), Util("Duration: ", Units.Seconds));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterUncommon()
        {
            var arms = ArmsRace.Instance;
            AddItem(arms?.ItemDef, c => new List<float> { arms.missileCount + arms.missileCountPerStack * (c - 1), arms.damageCoeff, arms.cooldown },
                Util("Missiles per Barrage: ", Units.Number), Dmg("Missile Damage: "), Util("Cooldown: ", Units.Seconds));

            var bear = BearArmor.Instance;
            AddItem(bear?.ItemDef, c => new List<float> { bear.armor + bear.armorPerStack * (c - 1) },
                new Line("Armor: ", StatType.Armor, Units.Number));

            var gloves = BoxingGloves.Instance;
            AddChanceItem(gloves?.ItemDef, (luck, c) => new List<float> { ChanceWithLuck((gloves.chance + gloves.chanceStack * (c - 1)) * 0.01f, luck), gloves.damageMult },
                Util("Knockback Chance: "), Dmg("Damage: "));

            //Rolled with 0 luck (Util.CheckRoll(chance, 0)).
            AddItem(ElitesDropItems.Instance?.ItemDef, c => new List<float> { (ElitesDropItems.cloverPercentageDropChance + ElitesDropItems.cloverPercentageDropChancePerStack * (c - 1)) * 0.01f },
                Util("Elite Item Drop Chance: "));

            AddItem(EnergyCell.Instance?.ItemDef, c => new List<float> { EnergyCell.atkSpdIncrease * c, EnergyCell.atkSpdIncreaseLowHealth * c },
                Dmg("Attack Speed: "), Dmg("Max Bonus at Low Health: "));

            //First stack's gold cap scales with difficulty, extra stacks add a flat amount (GoldenGunBehavior.FixedUpdate).
            AddItem(GoldenGun.Instance?.ItemDef, c => new List<float>
                {
                    (GoldenGun.buffCount + GoldenGun.buffCountPerStack * (c - 1)) * 0.01f,
                    (Run.instance ? Run.instance.GetDifficultyScaledCost((int)GoldenGun.goldCap, Stage.instance ? Stage.instance.entryDifficultyCoefficient : Run.instance.difficultyCoefficient) : (int)GoldenGun.goldCap) + GoldenGun.goldCapPerStack * (c - 1)
                },
                Dmg("Max Damage: "), Gold("Gold for Max Damage: "));

            var heart = GuardiansHeart.Instance;
            if (heart != null && heart.useFullInvuln.Value)
                AddItem(heart.ItemDef, c => new List<float> { heart.shield * c },
                    Util("Shield: ", Units.PercentHealth));
            else
                AddItem(heart?.ItemDef, c => new List<float> { heart.shield * c, heart.armor * c },
                    Util("Shield: ", Units.PercentHealth), new Line("Armor on Shield Break: ", StatType.Armor, Units.Number));

            var jewel = Jewel.Instance;
            AddItem(jewel?.ItemDef, c => new List<float> { jewel.barrierInitial + jewel.barrierStack * (c - 1) },
                Heal("Barrier: ", Units.PercentHealth));

            var mortar = MortarTube.Instance;
            AddChanceItem(mortar?.ItemDef, (luck, c) => new List<float> { ChanceWithLuck(mortar.procChance * 0.01f, luck), mortar.damageCoeff + mortar.stackDamageCoeff * (c - 1) },
                Util("Chance: "), Dmg("Damage: "));

            AddItem(PrisonShackles.Instance?.ItemDef, c => new List<float> { PrisonShackles.attackSpeedSlowMultiplier, PrisonShackles.duration + PrisonShackles.durationStack * (c - 1) },
                Util("Enemy Attack Speed Slow: "), Util("Duration: ", Units.Seconds));

            var medallion = RoyalMedallion.Instance;
            AddChanceItem(medallion?.ItemDef, (luck, c) => new List<float> { ChanceWithLuck(medallion.procChance * 0.01f, luck), medallion.buffDuration + medallion.buffDurationStack * (c - 1) },
                Util("Chance: "), Util("Buff Duration: ", Units.Seconds));

            AddItem(RustyJetpack.Instance?.ItemDef, c => new List<float> { RustyJetpack.jumpBonus + RustyJetpack.jumpBonusStack * (c - 1) },
                Util("Jump Height: "));

            var shopper = SmartShopper.Instance;
            AddItem(shopper?.ItemDef, c => new List<float> { shopper.moneyMult + shopper.moneyMultStack * (c - 1) },
                new Line("Gold from Kills: ", StatType.Gold, Units.Percentage));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterRare()
        {
            AddItem(HitList.Instance?.ItemDef, c => new List<float> { HitList.Instance.damagePerStack },
                Dmg("Base Damage per Target Killed: ", Units.Number));

            var threader = HyperThreader.Instance;
            AddChanceItem(threader?.ItemDef, (luck, c) => new List<float> { ChanceWithLuck(threader.chance * 0.01f, luck), threader.bounceCount + threader.bounceCountPerStack * (c - 1) },
                Util("Chance: "), Dmg("Bounces: ", Units.Number));

            var permafrost = Permafrost.Instance;
            AddChanceItem(permafrost?.ItemDef, (luck, c) => new List<float> { ChanceWithLuck(permafrost.procChancePercentage * c * 0.01f, luck) },
                Util("Freeze Chance: "));

            var thallium = Thallium.Instance;
            AddChanceItem(thallium?.ItemDef, (luck, c) => new List<float> { ChanceWithLuck(thallium.chance * 0.01f, luck), thallium.duration + thallium.durationPerStack * (c - 1) },
                Util("Chance: "), Util("Duration: ", Units.Seconds));

            //Uses the whole team's count in game; this shows the holder's.
            AddItem(USB.Instance?.ItemDef, c => new List<float> { USB.CalcDamagePercent(c) },
                Dmg("Boss Damage: ", Units.PercentHealth));

            var ring = WickedRing.Instance;
            if (ring != null && ring.useAlternateVersion.Value)
                AddItem(ring.ItemDef, c => new List<float> { ring.cdr + ring.cdrStack * (c - 1) },
                    Util("Cooldown Reduction on Kill: ", Units.Seconds));
            else
                AddItem(ring?.ItemDef, c => new List<float> { ring.bonusCrit * 0.01f, ring.cdr + ring.cdrStack * (c - 1) },
                    Dmg("Crit Chance: "), Util("Cooldown Reduction on Crit: ", Units.Seconds));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterEquipmentStats()
        {
            try
            {
                var jar = CreateGhostTargeting.Instance;
                AddEquipment(jar?.EquipmentDef, () => new List<float> { CreateGhostTargeting.ghostDurationSecondsPlayer, jar.ghostsPerCommon, jar.maxGhosts },
                    Util("Ghost Duration: ", Units.Seconds), Util("Ghosts per Use: ", Units.Number), Util("Max Ghosts: ", Units.Number));

                AddEquipment(DroneRepairKit.Instance?.EquipmentDef, () => new List<float> { DroneRepairKit.buffDuration, DroneRepairKit.buffAttackSpeed, DroneRepairKit.buffCDReduction, DroneRepairKit.buffArmor },
                    Util("Duration: ", Units.Seconds), Dmg("Drone Attack Speed: "), Util("Drone Cooldown Reduction: "), new Line("Drone Armor: ", StatType.Armor, Units.Number));

                AddEquipment(LostDoll.Instance?.EquipmentDef, () => new List<float> { LostDoll.healthCoefficient, LostDoll.selfHurtCoefficient },
                    Dmg("Damage: ", Units.PercentHealth), new Line("Self Damage: ", StatType.Health, Units.PercentHealth));

                AddEquipment(Prescriptions.Instance?.EquipmentDef, () => new List<float> { Prescriptions.buffDuration, Prescriptions.buffDamageMultiplier, Prescriptions.buffAttackSpeed },
                    Util("Duration: ", Units.Seconds), Dmg("Damage: "), Dmg("Attack Speed: "));

                var thqwibs = Thqwibs.Instance;
                AddEquipment(thqwibs?.EquipmentDef, () => new List<float> { thqwibs.projectileCount, thqwibs.damageCoefficient },
                    Dmg("Projectiles: ", Units.Number), Dmg("Damage per Projectile: "));
            }
            catch (Exception e)
            {
                ClassicItemsReturnsPlugin.ModLogger.LogError("Failed to register LookingGlass equipment stats: " + e);
            }
        }
    }
}
