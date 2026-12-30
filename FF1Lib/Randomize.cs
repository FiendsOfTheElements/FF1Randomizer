using FF1Lib.Music;
using FF1Lib.Procgen;
using RomUtilities;
namespace FF1Lib;

// ReSharper disable once InconsistentNaming
public class TileCount
{
	public int count { get; set; } = 0;
	public SortedSet<MapIndex> maps { get; set; } = new SortedSet<MapIndex>();
}
public partial class FF1Rom : NesRom
{
	public const int LevelRequirementsOffset = 0x6CC81;
	public const int LevelRequirementsSize = 3;
	public const int LevelRequirementsCount = 49;

	public const int GoldItemOffset = 108; // 108 items before gold chests
	public const int GoldItemCount = 68;
	//public List<int> UnusedGoldItems = new List<int> { 110, 111, 112, 113, 114, 116, 120, 121, 122, 124, 125, 127, 132, 158, 165, 166, 167, 168, 170, 171, 172 };

	public ItemNames ItemsText;
	public GearPermissions ArmorPermissions;
	public GearPermissions WeaponPermissions;
	public SpellPermissions SpellPermissions;
	public GameClasses ClassData;
	public RngTables RngTables;
	public TileSetsData TileSetsData;
	public ZoneFormations ZoneFormations;
	public StandardMaps Maps;
	public NpcObjectData NpcData;
	public DialogueData Dialogues;
	public MenuText MenuText;
	public TalkRoutines TalkRoutines;
	public StartingItems StartingItems;
	public EncounterRate EncounterRates;
	public EnemyText EnemyText;
	public EnemyScripts EnemyScripts;
	public EnemyPatternData EnemySprites;
	public ShopData ShopData;
	public MusicTracks Music;
	public NewMusic NewMusic;
	public ExtAltFiends ExtAltFiends;

	public DeepDungeon DeepDungeon;

	public OwMapExchange OverworldMapData;
	public Teleporters Teleporters;
	public Overworld Overworld;

	private SanityCheckerV2 sanityChecker = null;
	private PlacementContext PlacementContext = null;

	private Blob SavedHash;

	public ResourcePackSettings ResourcePackSettings;

	public void LoadSharedDataTables()
	{
		ItemsText = new ItemNames(this);
		ArmorPermissions = new GearPermissions(0x3BFA0, (int)Item.Cloth, this);
		WeaponPermissions = new GearPermissions(0x3BF50, (int)Item.WoodenNunchucks, this);
		SpellPermissions = new SpellPermissions(this);
		ClassData = new GameClasses(WeaponPermissions, ArmorPermissions, SpellPermissions, this);
	}

	public delegate Task ProgressMessage(int step, int max, string message);

	public delegate Task ReportProgress(string message = "", int addMax = 0);

	int currentStep = 0;
	int maxSteps = 0;
	public ProgressMessage ProgressCallback;

	public async Task Progress(string message = "", int addMax = 0)
	{
		maxSteps += addMax;
		currentStep += 1;
		if (ProgressCallback != null)
		{
			await ProgressCallback(currentStep, maxSteps, message);
		}
	}

	public async Task<Flags> Randomize(Blob seed, Flags flags, Preferences preferences)
	{
		// Confirm ROM integrity
		if (flags.TournamentSafe) AssureSafe();

		// Copy flags for various use
		Flags flagsForRng = flags.ShallowCopy();
		Flags unmodifiedFlags = flags.ShallowCopy();

		// Setup Rng
		Blob resourcesPackHash = GenerateRng(flagsForRng, seed);

		// Collapse tristate flags
		flags = Flags.ConvertAllTriState(flags, rng);

		await this.Progress("Beginning Randomization", 15);

		// move some CHR around to make pub sign -- this could get replaced in resource pack
		// import, but we need to do this now because we won't know for sure how a resource
		// pack will map tiles; we could also just change the pointers, but moving the CHR
		// makes it more explicit and will be easier to change later
		MakePubSign();
		// insert map tiles used for various features
		AddNewChars();
		// load resource pack data that needs to go into initial ROM before
		// data is read
		// resource pack goes after map derp; Later could make this more efficient.
		await this.LoadFunTiles(preferences, new MT19337(funRng.Next()));
		ResourcePackSettings = new();
		await this.LoadResourcePackPreROM(flags.ResourcePack, flags, preferences, ResourcePackSettings);


		// Load Initial Data
		RngTables = new(this);
		TileSetsData = new(this);
		ZoneFormations = new(this);
		Overworld = new(this, flags, ZoneFormations, rng);
		await Overworld.LoadMapExchange();
		ItemsText = new ItemNames(this);
		ArmorPermissions = new GearPermissions(0x3BFA0, (int)Item.Cloth, this);
		WeaponPermissions = new GearPermissions(0x3BF50, (int)Item.WoodenNunchucks, this);
		SpellPermissions = new SpellPermissions(this);
		ClassData = new GameClasses(WeaponPermissions, ArmorPermissions, SpellPermissions, this);
		Teleporters = new Teleporters(this, Overworld.MapExchangeData);
		Maps = new StandardMaps(this, Teleporters, flags);
		NpcData = new NpcObjectData(Maps, flags, rng, this);
		TalkRoutines = new TalkRoutines();
		Dialogues = new DialogueData(this);
		MenuText = new MenuText(this);
		ShopData = new ShopData(flags, this);
		EncounterRates = new EncounterRate(this);
		EnemyScripts = new EnemyScripts(this);
		EnemyText = new EnemyText(this);
		EnemySprites = new EnemyPatternData(this);
		Music = new MusicTracks();
		ExtAltFiends = new ExtAltFiends(flags);


		await this.Progress();

		// Expand ROM, move data around
		GlobalHacks();



		// Fun Stuff -- running early so that changes here don't overwrite more important flag stuff below
		ChangeLute(preferences.ChangeLute, Dialogues, new MT19337(funRng.Next()));
		ChangeFountainText(preferences.FunFountainText, Dialogues, new MT19337(funRng.Next()));
		TitanSnack(preferences.TitanSnack, NpcData, Dialogues, new MT19337(funRng.Next()));
		HurrayDwarfFate(preferences.HurrayDwarfFate, NpcData, Dialogues, new MT19337(funRng.Next()));
		PaletteSwap(preferences.PaletteSwap && !flags.EnemizerEnabled, new MT19337(funRng.Next()));
		// TeamSteak() must run before FunEnemyNames() because if "Random" is chosen for preferences.TeamSteak,
		// that choice is resolved in TeamSteak(), and FunEnemyNames() needs to know which funny name to swap in.
		//TeamSteak(flags, preferences, new MT19337(funRng.Next()));
		FunEnemySprites(flags, preferences, new MT19337(funRng.Next()));
		await SetFunFiendSprites(flags, preferences, new MT19337(funRng.Next()));
		//SetRobotChickenGraphics(preferences);
		SetFunEnemyExtras(flags, preferences, Dialogues, new MT19337(funRng.Next()));
		SetFunEnemyNames(flags, preferences, new MT19337(funRng.Next()));
		InvertPitchFrequencies(preferences);

		// load resource pack data that requires the ROM expansion that just took place
		await this.LoadResourcePackPostROM(flags.ResourcePack, Dialogues, EnemyScripts, preferences);


		TalkRoutines.TransferTalkRoutines(this, flags);
		Dialogues.TransferDialogues();

		// Apply general fixes and hacks
		await FF1Text.AddNewIcons(this, flags, unmodifiedFlags, preferences, ResourcePackSettings);
		Music.ShuffleMusic(this, preferences, new MT19337(funRng.Next()));
		NewMusic = new NewMusic(this);
		Bugfixes(flags);
		GlobalImprovements(flags, Maps, preferences);
		MiscHacks(flags, rng);
		var oldItemNames = ItemsText.ToList();
		MapIndex warmMechFloor = MapIndex.SkyPalace4F;

		// Load Ressources Packs Maps
		LoadResourcePackMaps(flags.ResourcePack, Maps, Teleporters);

		await this.Progress();

		// Game Modes
		DeepDungeon = new DeepDungeon(Maps, Teleporters, NpcData, TileSetsData, flags, this);
		if (flags.GameMode == GameModes.DeepDungeon)
		{
			await this.Progress("Generating Deep Dungeon's Floors...", 2);

			DeepDungeon.Generate(rng, Overworld, EncounterRates, ZoneFormations, Dialogues);
			DeepDungeonFloorIndicator(flags, preferences);
			warmMechFloor = (MapIndex)DeepDungeon.WarMechFloor;

			await this.Progress("Generating Deep Dungeon's Floors... Done!");
		}
		DesertOfDeath.ApplyDesertModifications((bool)flags.DesertOfDeath, this, ZoneFormations, Overworld, NpcData, Dialogues, Music);
		Spooky(TalkRoutines, NpcData, Dialogues, ZoneFormations, Maps, rng, flags);
		BlackOrbMode(TalkRoutines, Dialogues, flags, preferences, rng, new MT19337(funRng.Next()));
		await Maps.ProcgenDungeons(this, rng);
		DraculasCurse(Overworld, Teleporters, rng, flags);

		await this.Progress();

		// Maps
		GeneralMapHacks(flags, Overworld, Maps, ZoneFormations, TileSetsData, rng);
		Maps.Update(ZoneFormations, rng);
		foreach (var shop in ShopData.Shops)
		{
			if (Maps.ShuffledShopLocations.TryGetValue(shop.TileId, out var town))
				shop.MoveToTown(town);
		}
		if (flags.NoOverworld) await this.Progress("Linking NoOverworld's Map", 1);
		NoOverworld(Overworld.DecompressedMap, Maps, Teleporters, TileSetsData, TalkRoutines, Dialogues, NpcData, flags, rng);
		UpdateToFR(Maps, Teleporters, TileSetsData, flags, rng);
		Overworld.Update(Teleporters);
		Teleporters.ShuffleEntrancesAndFloors(Overworld.OverworldMap, rng, flags);

		EncounterRates.ScaleEncounterRate(flags);

		// Tile Sets
		TileSetsData.Update(flags, rng);
		TileSetsData.UpdateTrapTiles(this, ZoneFormations, flags, rng);
		await DamageTilesHack(flags, Overworld);

		await this.Progress();

		// NPCs
		Dialogues.UpdateNPCDialogues(flags, rng);
		PacifistBat(Maps, TalkRoutines, NpcData);
		TalkRoutines.Update(flags);
		ClassAsNPC(flags, TalkRoutines, NpcData, Dialogues, Maps, rng);

		// Relocate chests need to happen after NPCs, before logic
		await new RelocateChests(this).RandomlyRelocateChests(rng, Maps, TileSetsData, Teleporters, NpcData, flags);

		// Spells
		CraftNewSpellbook(EnemyScripts, flags, rng);
		SpellBalanceHacks(flags, rng);
		TranceHasStatusElement(flags.TranceHasStatusElement);
		ShuffleMagicLevels(EnemyScripts, rng, (bool)flags.MagicLevels, (bool)flags.MagicPermissions, (bool)flags.MagicLevelsTiered, (bool)flags.MagicLevelsMixed);

		var extConsumables = new ExtConsumables(ShopData, this, flags, rng);
		extConsumables.LoadSpells();

		SpellNames(flags, preferences, rng);

		// Create items
		Etherizer(flags.Etherizer, ItemsText);



		Weaponizer(flags, rng);
		ArmorCrafter(flags, rng);
		new RibbonShuffle(this, rng, flags, ItemsText, ArmorPermissions).Work();

		ItemMagic(flags, rng);

		DoubleWeaponCritRates(flags.WeaponCritRate);
		List<int> weaponBlursesValues = Enumerable.Repeat(0, 40).ToList();
		RandomWeaponBonus(flags, preferences.CleanBlursedEquipmentNames, weaponBlursesValues, rng);
		RandomArmorBonus(flags, preferences.CleanBlursedEquipmentNames, rng);
		IncreaseWeaponBonus(flags.WeaponBonuses, flags.WeaponTypeBonusValue);

		// Starting Inventory
		StartingItems = new StartingItems(new() { }, rng, flags, this);

		// Placement Context
		var priceList = Get(0x37C00, 0x200).ToUShorts().Select(x => (int)x).ToList(); // Temporary until we extract price
		PlacementContext = (flags.GameMode != GameModes.DeepDungeon) ?
			new PlacementContext(StartingItems, new() { }, priceList, rng, flags) :
			new PlacementContext(StartingItems, new() { }, DeepDungeon.PlacedItems, DeepDungeon.ChestLocations, priceList, rng, flags);

		// Shops
		ShopData.ShuffleShops(rng, PlacementContext.ExcludedItemsFromShops, Teleporters.ConeriaTownEntranceItemShopIndex);
		ShopData.ShuffleMagicLocations((bool)flags.MagicShopLocs, (bool)flags.MagicShopLocationPairs, rng);
		ShopData.ShuffleMagicShops((bool)flags.MagicShops, rng);
		extConsumables.AddNormalShopEntries();
		new ShopKiller(Maps, ShopData, rng, flags, this).KillShops();
		new LegendaryShops(rng, flags, Maps, ShopData, TileSetsData, this).PlaceShops();
		extConsumables.ReplaceRepurposedWeapons();
		ShopData.MixShopInventories(rng);

		await this.Progress("Building Placement Logic");

		// Create Logic Checker
		sanityChecker = new SanityCheckerV2(Maps, Overworld, NpcData, Teleporters, TileSetsData, this, ShopData.ItemShopSlot, flags);
		if (!sanityChecker.CheckSanity(ItemLocations.AllQuestItemLocations.ToList(), null, flags, true).Complete) throw new InsaneException("Not Completable");

		await this.Progress(flags.VanillaPlacement ? "Placing Treasures" : "Shuffling Treasures");

		// Item Placement
		ItemPlacement itemPlacement = ItemPlacement.Create(this, flags, PlacementContext, ShopData.ItemShopSlot, Overworld, sanityChecker);
		itemPlacement.PlaceItems(rng);

		NpcData.UpdateItemPlacement(itemPlacement.PlacedItems);
		ShopData.UpdateShopSlotPlacement(itemPlacement.PlacedItems);

		List<string> funMessages = new()
		{
			"Placing Out of Bound Bat",
			"Cleaning up Lich's closet",
			"Labelling pots in Sarda's Cave",
			"Partying in the Bat Party Room",
			"Buffing up NPC's path-blocking AI",
			"Debugging WarMech's software",
			"Knocking down some impertinent fools",
			"Sending Garland 2,000 years in the past",
			"Giving a snack to Titan while waiting for the main course",
			"Disguising Astos",
			"Cursing the Elf Prince",
			"Stealing Matoya's Crystal",
			"Abducting Princess Sara",
			"Placing the worst skills in Medusa's script",
			"Applying for a Bridge building permit",
			"Reticulating Splines",
			"Digging Cave Holes",
			"Bottling the Fairy",
			"Floating the Sky Castle",
			"Locking the door in Temple of Fiends",
			"Teaching Kraken Kung Fu",
			"Raising the Lich",
		};

		funMessages.AddRange(Enumerable.Repeat("Finalizing", funMessages.Count * 4).ToList());

		await this.Progress(funMessages.PickRandom(rng));

		// Enemies
		if ((bool)flags.AlternateFiends && !flags.SpookyFlag) await this.Progress("Creating new Fiends", 1);
		AlternativeFiends(ExtAltFiends, EnemyScripts, rng, flags);
		TransformFinalFormation(flags, rng);
		DoEnemizer(EnemyScripts, ZoneFormations, flags, rng);

		ShuffleEnemyScripts(rng, flags);
		EnemyScripts.ShuffleEnemySkillsSpells(this, rng, flags);
		StatusAttacks(flags, rng);
		ShuffleUnrunnable(rng, flags);
		AllowStrikeFirstAndSurprise(flags.WaitWhenUnrunnable, (bool)flags.UnrunnablesStrikeFirstAndSurprise);
		ShuffleSurpriseBonus((bool)flags.EnemyFormationsSurprise, rng);

		// After unrunnable shuffle and before formation shuffle
		WarMechMode.Process(this, flags, NpcData, ZoneFormations, Dialogues, rng, Maps, warmMechFloor);
		FightBahamut(flags, preferences, TalkRoutines, NpcData, ZoneFormations, Dialogues, Maps, EnemyScripts, rng);
		Astos(NpcData, Dialogues, TalkRoutines, EnemyScripts, flags, rng);
		EnableSwolePirates((bool)flags.SwolePirates);
		ExtAltFiends.ExtendedFiendsUpdate(NpcData, Dialogues, this, rng);

		FiendShuffle((bool)flags.FiendShuffle, rng);
		ScaleEnemyStats(rng, flags);
		ScaleBossStats(rng, flags);
		ScaleSleep(rng, flags);

		// Encounters
		ZoneFormations.ShuffleEnemyFormations(rng, flags.FormationShuffleMode, flags.EnemizerEnabled);
		ZoneFormations.UnleashWarMECH(flags.WarMECHMode == WarMECHMode.Unleashed || flags.WarMECHMode == WarMECHMode.All);

		await this.Progress();

		// Misc
		EnableAirBoat(flags);
		ApplyInconveniences(flags, rng, Dialogues, MenuText, ItemsText);
		RngTables.Update(flags, rng);
		DisableMinimap(flags.DisableMinimap);
		ImproveTurnOrderRandomization(flags.ImproveTurnOrderRandomization, rng);
		SavingHacks(Overworld, flags);
		ImprovedClinic(flags.ImprovedClinic && !(bool)flags.RecruitmentMode);
		IncreaseDarkPenalty((bool)flags.IncreaseDarkPenalty);
		IncreaseRegeneration((bool)flags.IncreaseRegeneration);
		SetPoisonMode(flags.PoisonMode, flags.PoisonSetDamageValue);
		new QuickMiniMap(this, Overworld.DecompressedMap).EnableQuickMinimap(flags.SpeedHacks || Overworld.MapExchange != null, Music);
		EnableDockAnywhere(flags);
		SetRNG(flags);

		// These two MUST go in this order, and MonsterInABox must run third.
		new TreasureStacks(this, flags).SetTreasureStacks();
		OpenChestsInOrder((bool)flags.OpenChestsInOrder && !flags.Archipelago);

		await this.Progress();

		NPCHints(rng, NpcData, Maps, Dialogues, flags, PlacementContext, sanityChecker, itemPlacement, ShopData);
		SkyWarriorSpoilerBats(rng, flags, NpcData, Dialogues, EnemyScripts);

		MonsterInABox(itemPlacement, ZoneFormations, TileSetsData, NpcData, Dialogues, rng, flags);

		ExpGoldBoost(flags);
		ScalePrices(ShopData, flags, rng, ((bool)flags.ClampMinimumPriceScale), ShopData.ItemShopSlot, flags.ImprovedClinic);
		extConsumables.AddExtConsumables();
		FixMute(flags);
		FuckIce(flags);

		await this.Progress();

		// Party
		PartyGeneration(rng, flags, preferences);
		PubReplaceClinic(rng, Maps, flags);

		// Experience
		ScaleAllAltExp(flags);
		XpAdmissibility((bool)flags.NonesGainXP, flags.DeadsGainXP);
		SetProgressiveScaleMode(flags);
		var expChests = new ExpChests(itemPlacement.PlacedItems, this, flags, rng);
		expChests.BuildExpChests();

		// Classes Features
		ClassesBalances(flags, rng);
		ClassData.SetMPMax(flags);
		ClassData.SetMpGainOnMaxGain(flags, this);
		ClassData.RaiseThiefHitRate(flags);
		ClassData.RaiseRedMageHitRate(flags);
		ClassData.BuffThiefAGI(flags);
		ClassData.EarlierHighTierMagicCharges(flags);
		ClassData.CustomSpellPermissions(flags, rng);
		ClassData.Randomize(flags, rng, oldItemNames, ItemsText, this);
		ClassData.ProcessStartWithRoutines(flags, weaponBlursesValues, this);
		EnableRandomPromotions(flags, rng);

		await this.Progress();


		RollCredits(rng);

		InGameTracker(flags, unmodifiedFlags, preferences);
		StatsTrackingHacks(flags, preferences);
		if ((bool)flags.IsShipFree || flags.Archipelago) Overworld.SetShipLocation(255);
		if (flags.TournamentSafe || preferences.CropScreen) ActivateCropScreen();

		// Quality of Life Stuff
		ShopUpgrade(flags, Dialogues, preferences);
		QualityOfLifeHacks(flags, preferences);
		if (flags.MixedShopPurchases) EnableMixedShops(flags);
		UseVariablePaletteForCursorAndStone(preferences.ThirdBattlePalette || flags.ResourcePack != null);
		EnableModernBattlefield(preferences.ModernBattlefield);
		DynamicWindowColor(preferences.MenuColor);
		EnableThrow(flags);
		if (flags.ShowBossScriptCounter) InstallBossScriptCounter(preferences.ModernBattlefield);
		EnableDragoon(flags);




		await this.Progress();

		// Custom Sprites
		if (preferences.SpriteSheet != null)
		{
			using (var stream = new MemoryStream(Convert.FromBase64String(preferences.SpriteSheet)))
			{
				await SetCustomPlayerSprites(stream, preferences.ThirdBattlePalette, preferences.MapmanSlot);
			}
		}

		// Archipelago
		if (flags.Archipelago)
		{
			Archipelago exporter = new Archipelago(this, itemPlacement, sanityChecker, expChests, PlacementContext, Overworld.Locations, seed, flags, unmodifiedFlags, preferences, rng);
			Utilities.ArchipelagoCache = exporter.Work();
		}

		// Spoilers
		if (flags.Spoilers && sanityChecker != null) new ExtSpoiler(this, sanityChecker, ShopData, ItemsText, itemPlacement.PlacedItems, Overworld, PlacementContext, WeaponPermissions, ArmorPermissions, flags).WriteSpoiler();

		// Write back everything
		ItemsText.Write(this, flags.GameMode == GameModes.DeepDungeon ? new List<Item>() : ItemLists.UnusedGoldItems.ToList());
		TalkRoutines.Write(this);
		NpcData.Write(TalkRoutines.ScriptPointers);
		Dialogues.Write();
		EnemyText.Write(this);
		ShopData.StoreData();

		EnemyScripts.Write(this);
		EnemySprites.Write();
		EncounterRates.Write();
		itemPlacement.Write();

		Maps.Write();
		if (preferences.ShowEncounterCounter)
			InstallEncounterCounter(preferences);
		TileSetsData.Write();
		ZoneFormations.Write(this);
		StartingItems.Write();
		RngTables.Write(this, flags);
		Teleporters.Write();
		Overworld.Write();
		ArmorPermissions.Write(this);
		WeaponPermissions.Write(this);
		SpellPermissions.Write(this);
		ClassData.Write(this);
		MenuText.Write(this);
		Music.Write(this, flags, preferences);
		NewMusic.Write(this, preferences, flags, new MT19337(funRng.Next()));

		await this.Progress();

		uint last_rng_value = rng.Next();

		// Final ROM writes
		WriteSeedAndFlags(seed.ToHex(), flags, flagsForRng, unmodifiedFlags, resourcesPackHash.ToHex(), last_rng_value);
		if (flags.TournamentSafe) Put(0x3FFE3, Blob.FromHex("66696E616C2066616E74617379"));

		await this.Progress("Randomization Completed");
		return flags;
	}
}
