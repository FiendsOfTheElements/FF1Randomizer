using System.Numerics;
using System.Reflection;
using Newtonsoft.Json;
using System.IO.Compression;
using static FF1Lib.FF1Rom;
using FF1Lib.Sanity;
using System.ComponentModel;

namespace FF1Lib
{
	public partial class Flags : IIncentiveFlags, IScaleFlags, IVictoryConditionFlags, IFloorShuffleFlags, IItemPlacementFlags
	{
		public bool ExtConsumablesEnabled => ExtConsumableSet != ExtConsumableSet.None;
		public bool IncentivizeRibbon2 => false;
		public bool Incentivize65K => false;
		public bool IncentivizeBad => false;
		public bool OrbsRequiredEnabled => !ShardHunt && (GameMode != GameModes.DeepDungeon);
		public bool OrbsRequiredOptionsEnabled => OrbsRequiredEnabled && (OrbsRequiredCount != 4 && OrbsRequiredCount != 0);
		public bool PoisonConstantValueEnabled => PoisonMode == PoisonModeOptions.Constant;
		public LoosePlacementMode LoosePlacementMode
		{
			get
			{
				if (LooseItemsSpreadPlacement == false) return LoosePlacementMode.Vanilla;
				if (LooseItemsSpreadPlacement == true && LooseItemsForwardPlacement == false) return LoosePlacementMode.Spread;
				return LoosePlacementMode.Forward;
			}
			set
			{
				switch (value)
				{
					case LoosePlacementMode.Vanilla:
						LooseItemsSpreadPlacement = false;
						LooseItemsForwardPlacement = false;
						break;
					case LoosePlacementMode.Spread:
						LooseItemsSpreadPlacement = true;
						LooseItemsForwardPlacement = false;
						break;
					case LoosePlacementMode.Forward:
						LooseItemsSpreadPlacement = true;
						LooseItemsForwardPlacement = true;
						break;
				}
			}
		}
		public bool IncentivizeFreeNPCsEnabled => (Treasures ?? true) && (NPCItems ?? true);
		public bool IncentivizeFetchNPCsEnabled => (Treasures ?? true) && (NPCFetchItems ?? true);
		public bool? MapCanalBridge => ((NPCItems) | (NPCFetchItems) | MapOpenProgression | MapOpenProgressionExtended) & (!DesertOfDeath);
		public bool DisableOWMapModifications => GameMode == GameModes.Standard && OwMapExchange != OwMapExchanges.None;
		// A random prerequisite can still resolve to true. Recheck after resolving the flags.
		public bool MixedShopsEnabled => ((Shops & MagicLevels) | (Shops & MagicShops) | (MagicLevels & MagicShops)) != false;
		public bool MixedShopsActive => MixedShops == true && MixedShopsEnabled;
		public bool MixedShopPurchases => MixedShopsActive && Shops == true;
		public bool LefeinSuperStoreEnabled => (ShopKillMode_White.Equals(ShopKillMode.None) && ShopKillMode_Black.Equals(ShopKillMode.None));
		public bool SpoilerBatsDontCheckOrbsEnabled => !SkyWarriorSpoilerBats.Equals(SpoilerBatHints.Vanilla);
		//public string Encoded => EncodeFlagsText(this);
		//public event PropertyChangedEventHandler PropertyChanged;

		// The philosophy governing item incentivizations works something like this:
		// 1. If the item is NOT being shuffled to another location it cannot be incentivized. (Duh)
		// 2. If the item is required to unlock any location OR is given to a not-shuffled NPC who gives
		//    such an item in return it is considered a MAIN item. (e.g. CROWN/SLAB with vanilla fetch quests)
		// 3. If the item is given to an NPC who themselves is shuffled it's considered a FETCH item.
		// 4. The vehicles now have their own incentivization flags apart from other progression items.

		// Ruby is required if Sarda is Required for the ROD
		public bool? RequiredRuby => !EarlySage & !NPCItems & !IsAirshipFree;
		public bool? UselessRuby => IsAirshipFree & !TitansTrove;
		public bool? IncentivizeRuby => (RequiredRuby & IncentivizeMainItems) | (!RequiredRuby & IncentivizeFetchItems & !UselessRuby);

		// If Canoe and Fetch Quests are unshuffled and there is no free canal or airship then TNT is required
		public bool? RequiredTnt => !NPCFetchItems & !NPCItems & !(IsCanalFree | IsAirshipFree);
		// If Fetch Items are vanilla and the player has a free Canal, do not incentivize TNT even if Other Quest Items are in the pool since there would be absolutely nothing to gain from TNT
		public bool? UselessTnt => !NPCFetchItems & (IsCanalFree | (IsAirshipFree & !MapOpenProgression));
		public bool? IncentivizeTnt => (RequiredTnt & IncentivizeMainItems) | (!RequiredTnt & IncentivizeFetchItems & !UselessTnt);

		public bool? IncentivizeCrown => (!(NPCFetchItems ?? false) && (IncentivizeMainItems ?? false)) || ((NPCFetchItems ?? false) && (IncentivizeFetchItems ?? false));
		public bool? IncentivizeSlab => (!(NPCFetchItems ?? false) && (IncentivizeMainItems ?? false)) || ((NPCFetchItems ?? false) && (IncentivizeFetchItems ?? false));
		public bool? IncentivizeBottle => (!(NPCFetchItems ?? false) && (IncentivizeMainItems ?? false)) || ((NPCFetchItems ?? false) && (IncentivizeFetchItems ?? false));
		public bool NoOverworld => GameMode == GameModes.NoOverworld;
		public bool DesertOfDeath => (GameMode == GameModes.Standard & OwMapExchange == OwMapExchanges.Desert);
		public bool VanillaPlacement => (bool)Treasures || (bool)ChestsKeyItems || (bool)NPCFetchItems || (bool)NPCItems;
		public bool? IsShipFree => FreeShip | NoOverworld;
		public bool? IsCanoeFree => FreeCanoe | DesertOfDeath;
		public bool? IsAirshipFree => FreeAirship & !NoOverworld & !DesertOfDeath;
		public bool? IsBridgeFree => FreeBridge | NoOverworld | DesertOfDeath;
		public bool? IsCanalFree => (FreeCanal & !NoOverworld) | DesertOfDeath;
		public bool? IsFloaterRemoved => ((NoFloater|IsAirshipFree) & !NoOverworld) | DesertOfDeath;
		public bool? IsCanalAvailable => !IsCanalFree & !NoOverworld;
		public bool? IsTailAvailable => !FreeTail & !NoTail;
		public bool? IncentivizeBridge => NPCItems & IncentivizeBridgeItem & !IsBridgeFree & !NoOverworld;
		public bool? IncentivizeCanoe => NPCItems & IncentivizeCanoeItem & !FreeCanoe & !DesertOfDeath;
		public bool? IncentivizeLute => NPCItems & !FreeLute & IncentivizeMainItems;
		public bool? IncentivizeShip => NPCItems & IncentivizeShipAndCanal & !IsShipFree & !NoOverworld;
		public bool? IncentivizeRod => NPCItems & !FreeRod & IncentivizeMainItems ;
		public bool? IncentivizeCube => NPCItems & IncentivizeMainItems;
		public bool? IncentivizeFloater => !IsAirshipFree & !IsFloaterRemoved & IncentivizeAirship;
		public bool? IncentivizePromotion => IsTailAvailable & IncentivizeTail;

		public bool? IncentivizeCanal => NPCFetchItems & IncentivizeShipAndCanal & IsCanalAvailable;
		public bool? IncentivizeCrystal => NPCFetchItems & IncentivizeFetchItems;
		public bool? IncentivizeHerb => NPCFetchItems & IncentivizeFetchItems;
		public bool? IncentivizeKey => NPCFetchItems & IncentivizeMainItems;
		public bool? IncentivizeChime => NPCFetchItems & IncentivizeMainItems;
		public bool? IncentivizeOxyale => NPCFetchItems & IncentivizeMainItems;

		public bool? IncentivizeAdamant => IncentivizeFetchItems;

		// AP includes every available quest item except Bridge, regardless of the saved incentive settings.
		private (string Name, string Icon, bool? Enabled)[] ItemIncentives =>
		[
			("Adamant", ", ", Archipelago | IncentivizeAdamant),
			("Bridge", ", ", IncentivizeBridge),
			("Bottle", ", ", Archipelago | IncentivizeBottle),
			("Canal", ", ", Archipelago ? IsCanalAvailable : IncentivizeCanal),
			("Canoe", ", ", Archipelago ? !IsCanoeFree : IncentivizeCanoe),
			("Chime", ", ", Archipelago | IncentivizeChime),
			("Cloth", ", ", IncentivizeBad),
			("Crown", ", ", Archipelago | IncentivizeCrown),
			("Crystal", ", ", Archipelago | IncentivizeCrystal),
			("Cube", ", ", Archipelago | IncentivizeCube),
			("Floater", ", ", Archipelago ? !IsFloaterRemoved : IncentivizeFloater),
			("Herb", ", ", Archipelago | IncentivizeHerb),
			("Key", ", ", Archipelago | IncentivizeKey),
			("Lute", ", ", Archipelago ? !FreeLute : IncentivizeLute),
			("Oxyale", ", ", Archipelago | IncentivizeOxyale),
			("Rod", ", ", Archipelago ? !FreeRod : IncentivizeRod),
			("Ruby", ", ", Archipelago | IncentivizeRuby),
			("Ship", ", ", Archipelago ? !IsShipFree : IncentivizeShip),
			("Slab", ", ", Archipelago | IncentivizeSlab),
			("Tail", ", ", Archipelago ? IsTailAvailable : IncentivizePromotion),
			("Tnt", ", ", Archipelago | IncentivizeTnt),
			("Masmune", "\U0001F5E1, ", IncentivizeMasamune & !NoMasamune),
			("Katana", "\U0001F5E1, ", IncentivizeKatana),
			("Vorpal", "\U0001F5E1, ", IncentivizeVorpal),
			("XCalber", "\U0001F5E1, ", IncentivizeXcalber & !NoXcalber),
			("Defense", "\U0001F5E1, ", IncentivizeDefCastWeapon),
			("Mage", "\U0001F9D9, ", IncentivizeOtherCastWeapon),
			("Thor", "\U0001F528, ", IncentivizeOffCastWeapon),
			("Opal", "\U0001F48D, ", IncentivizeOpal),
			("Power", "\U0001F94A, ", IncentivizeOtherCastArmor),
			("PowerRod", ", ", IncentivizePowerRod),
			("Black", "\U0001F9E5, ", IncentivizeOffCastArmor),
			("White", "\U0001F455, ", IncentivizeDefCastArmor),
			("Ribbon", "\U0001F380, ", IncentivizeRibbon),
			("Ribbon", "\U0001F380, ", IncentivizeRibbon2),
			("65000G", ", ", Incentivize65K),
		];

		public int IncentivizedShardCountMin => (ArchipelagoShards != false) ? Math.Min(ShardCount.GoalRange().Min, ShardPoolSize) : 0;
		public int IncentivizedShardCountMax => (ArchipelagoShards != false) ? Math.Min(ShardCount.GoalRange().Max, ShardPoolSize) : 0;
		public int IncentivizedItemCountMin => ArchipelagoShards == null ? ItemIncentives.Count(item => item.Enabled == true) : IncentivizedShardCountMin + ItemIncentives.Count(item => item.Enabled == true);
		public int IncentivizedItemCountMax => IncentivizedShardCountMax + ItemIncentives.Count(item => item.Enabled != false);

		public string IncentivizedItems => string.Concat(ItemIncentives
			.Where(item => item.Enabled != false)
			.Select(item => $"{item.Name}{(item.Enabled == null ? "?" : "")}{item.Icon}"))
			+ ((Archipelago == true && ArchipelagoShards != false) ? $"Shards({(IncentivizedShardCountMin != IncentivizedShardCountMax
					? $"{IncentivizedShardCountMin}-{IncentivizedShardCountMax}" : $"{IncentivizedShardCountMax}")})" : "")
			+ ((Archipelago == true && ArchipelagoShards == null) ? "?" : "");

		public bool IncentivizeKingConeria => (NPCItems ?? false) && (IncentivizeFreeNPCs ?? false);
		public bool IncentivizePrincess => (NPCItems ?? false) && (IncentivizeFreeNPCs ?? false);
		public bool IncentivizeBikke => (NPCItems ?? false) && (IncentivizeFreeNPCs ?? false);
		public bool IncentivizeSarda => (NPCItems ?? false) && (IncentivizeFreeNPCs ?? false);
		public bool IncentivizeCanoeSage => (NPCItems ?? false) && (IncentivizeFreeNPCs ?? false);
		public bool IncentivizeCaravan => (NPCItems ?? false) && (IncentivizeFreeNPCs ?? false);
		public bool IncentivizeCubeBot => (NPCItems ?? false) && (IncentivizeFreeNPCs ?? false);

		public bool IncentivizeFairy => (NPCFetchItems ?? false) && (IncentivizeFetchNPCs ?? false);
		public bool IncentivizeAstos => (NPCFetchItems ?? false) && (IncentivizeFetchNPCs ?? false);
		public bool IncentivizeMatoya => (NPCFetchItems ?? false) && (IncentivizeFetchNPCs ?? false);
		public bool IncentivizeElfPrince => (NPCFetchItems ?? false) && (IncentivizeFetchNPCs ?? false);
		public bool IncentivizeNerrick => (NPCFetchItems ?? false) && (IncentivizeFetchNPCs ?? false) && !NoOverworld;
		public bool IncentivizeLefein => (NPCFetchItems ?? false) && (IncentivizeFetchNPCs ?? false);
		public bool IncentivizeSmith => (NPCFetchItems ?? false) && (IncentivizeFetchNPCs ?? false);

		public int IncentivizedLocationCountMin => 0
			+ ((NPCItems ?? false) && (IncentivizeFreeNPCs ?? false) ? 7 : 0)
			+ ((NPCFetchItems ?? false) && (IncentivizeFetchNPCs ?? false) ? (!NoOverworld ? 7 : 6) : 0)
			+ ((IncentivizeMarsh ?? false) ? 1 : 0)
			+ ((IncentivizeEarth ?? false) ? 1 : 0)
			+ ((IncentivizeVolcano ?? false) ? 1 : 0)
			+ ((IncentivizeIceCave ?? false) ? 1 : 0)
			+ ((IncentivizeOrdeals ?? false) ? 1 : 0)
			+ ((IncentivizeSeaShrine ?? false) ? 1 : 0)
			+ ((IncentivizeConeria ?? false) ? 1 : 0)
			+ ((IncentivizeMarshKeyLocked ?? false) ? 1 : 0)
			+ ((IncentivizeTitansTrove ?? false) ? 1 : 0)
			+ ((IncentivizeSkyPalace ?? false) ? 1 : 0)
			+ ((IncentivizeCardia ?? false) ? 1 : 0);


		public int IncentivizedLocationCountMax => 0
			+ ((NPCItems ?? true) && (IncentivizeFreeNPCs ?? true) ? 7 : 0)
			+ ((NPCFetchItems ?? true) && (IncentivizeFetchNPCs ?? true) ? (!NoOverworld ? 7 : 6) : 0)
			+ ((IncentivizeMarsh ?? true) ? 1 : 0)
			+ ((IncentivizeEarth ?? true) ? 1 : 0)
			+ ((IncentivizeVolcano ?? true) ? 1 : 0)
			+ ((IncentivizeIceCave ?? true) ? 1 : 0)
			+ ((IncentivizeOrdeals ?? true) ? 1 : 0)
			+ ((IncentivizeSeaShrine ?? true) ? 1 : 0)
			+ ((IncentivizeConeria ?? true) ? 1 : 0)
			+ ((IncentivizeMarshKeyLocked ?? true) ? 1 : 0)
			+ ((IncentivizeTitansTrove ?? true) ? 1 : 0)
			+ ((IncentivizeSkyPalace ?? true) ? 1 : 0)
			+ ((IncentivizeCardia ?? true) ? 1 : 0);

		public int TrappedChestsFloor => 0
			+ ((ShardHunt && TCShards == TCOptions.All) ? ShardPoolSize : 0)
			+ ((TCKeyItems == TCOptions.All) ? 20 : 0)
		    + ((TCBetterTreasure == TCOptions.All) ? 46 : 0)
		    + ((TCMasaGuardian == true && TCBetterTreasure != TCOptions.All) ? 1 : 0)
			+ ((TrappedChaos == true) ? 1 : 0);

		public bool? ImmediatePureAndSoftRequired => (TouchMode != TouchMode.Standard) | Entrances | MapOpenProgression | RandomizeFormationEnemizer | RandomizeEnemizer;
		public bool? DeepCastlesPossible => Entrances & Floors;
		public bool? DeepTownsPossible => Towns & Entrances & Floors & EntrancesMixedWithTowns;
		public bool EnemizerEnabled => (bool)RandomizeFormationEnemizer | (bool)RandomizeEnemizer;
		public bool EnemizerDontMakeNewScripts => (bool)ShuffleSkillsSpellsEnemies & !((bool)EnemySkillsSpellsTiered);

		public bool? TrappedChestsEnabled => (bool)TrappedChaos | (bool)TCMasaGuardian | (TCBetterTreasure == TCOptions.All | TCKeyItems == TCOptions.All | TCShards == TCOptions.All) | ((TCBetterTreasure == TCOptions.Pooled | TCKeyItems == TCOptions.Pooled | TCShards == TCOptions.Pooled) & TCChestCount > 0) | (TCChestCount > 0);

		public bool IsAnythingLoose => IncentivizedItemCountMax > IncentivizedLocationCountMin
			|| (IncentivizeBridgeItem != true && FreeBridge != true)
			|| (!Archipelago && (IncentivizeMainItems != true || IncentivizeFetchItems != true
				|| (IncentivizeAirship != true && FreeAirship != true && NoFloater != true)
				|| (IncentivizeCanoeItem != true && FreeCanoe != true)
				|| (IncentivizeShipAndCanal != true && (FreeShip != true || FreeCanal != true))
				|| (IncentivizeTail != true && FreeTail != true && NoTail != true)));


		// changed in the randomizer, not in UI
		public bool OrbGraphicsInResourcePack { get; set; } = false;
	}
}
