using FF1Lib.procgen;
using FF1Lib.Procgen;
using FF1Lib.Sanity;
using RomUtilities;
using System.ComponentModel;
using System.IO.Compression;
using System.Threading.Tasks;
using System.Diagnostics;
using static FF1Lib.FF1Rom;

namespace FF1Lib
{
	public enum TownShopShuffleMode
	{
		[Description("No Shuffle")]
		None,
		[Description("Local Shuffle")]
		Local,
		[Description("Global Shuffle")]
		Global,
		Random
	}

	public enum ProcgenWaterfall
	{
		Off,
		[Description("Vanilla-Like")]
		Vanillish,
		[Description("Alt Layouts")]
		Alt,
		[Description("Long Hallway")]
		Hallway,
		Random,
		Pandemonium,
		Custom
	}

	public enum ProcgenWaterfallMode
	{
		[Description("Vanilla-Like")]
		Vanilla,
		Chaotic,
		Compact,
		[Description("Lattice-Like")]
		Lattice,
		[Description("Long Hallway")]
		Hallway,
		Random
	}

	public enum ProcgenWaterfallDensity
	{
		Normal,
		Sparse,
		Dense,
		Random
	}

	public enum ProcgenWaterfallHallwayLength
	{
		Short,
		Mid,
		Long,
		Absurd,
		Random
	}

	public enum ProcgenWaterfallEntrance
	{
		Anywhere,
		Furthest,
		Mid,
		Center,
		Fork,
		Maddening,
		Random
	}

	public partial class StandardMaps
	{
		public async Task ProcgenDungeons(FF1Rom rom, MT19337 rng)
		{
			if ((bool)flags.ProcgenEarth)
			{
				LoadPregenDungeon(rng, teleporters, "earthcaves.zip");

				// Here's the code to generate from scratch, but it takes too long in the browser.
				// So we get one from the pregen pack above.
				//
				// var newmaps = await NewDungeon.GenerateNewDungeon(rng, this, MapIndex.EarthCaveB1, maps, npcdata, this.Progress);
				// foreach (var newmap in newmaps) {
				//   this.ImportCustomMap(maps, teleporters, overworldMap, npcdata, newmap);
				//  }
			}

			if (flags.ProcgenWaterfall != ProcgenWaterfall.Off)
			{
				await rom.Progress("Excavating Waterfall", 1);
				Stopwatch sw = new();
				sw.Reset();
				sw.Start();
				DoProcgenWaterfall(teleporters, mapObjects[(int)MapIndex.Waterfall], rng);
				sw.Stop();
				TimeSpan ts = sw.Elapsed;
				Console.WriteLine($"Gen time: {ts.Minutes * 60 + (double)ts.Seconds + ts.Milliseconds / 1000.0} seconds");
			}

			FlipMaps(flags, rng);
			if (flags.ProcgenSkyBridge != ProcgenSkyBridgeMode.Off)
			{
				await rom.Progress("Generating Bridge of Destiny", 1);
				PgSkyBridge.Generate(maps[(int)MapIndex.SkyPalace5F], rng, flags.ProcgenSkyBridge);
			}
		}

		public void Update(ZoneFormations formations, MT19337 rng)
		{
			// Towns
			EnableLefeinShops((bool)flags.LefeinShops);
			EnableMelmondClinic((bool)flags.MelmondClinic);
			RandomVampireAttack((bool)flags.RandomVampAttack, (bool)flags.LefeinShops, (bool)flags.RandomVampAttackIncludesConeria, rng);
			ShuffledShopLocations.Clear();
			var shuffle = new TownShopShuffle(this, rng);
			ShuffleConeria(flags.ShuffleConeriaShops, AttackedTown == MapIndex.ConeriaTown, shuffle);
			ShufflePravoka(flags.ShufflePravokaShops, AttackedTown == MapIndex.Pravoka, shuffle);
			ShuffleCrescentLake(flags.ShuffleCrescentLakeShops, AttackedTown == MapIndex.CrescentLake, shuffle);
			ShuffleElfland(flags.ShuffleElflandShops, AttackedTown == MapIndex.Elfland, shuffle);
			ShuffleGaia(flags.ShuffleGaiaShops, AttackedTown == MapIndex.Gaia, shuffle);
			ShuffleLefein(flags.ShuffleLefeinShops, AttackedTown == MapIndex.Lefein, shuffle);
			ShuffleMelmond(flags.ShuffleMelmondShops, (bool)flags.MelmondClinic, shuffle);
			ShuffleOnrac(flags.ShuffleOnracShops, AttackedTown == MapIndex.Onrac, shuffle);
			shuffle.PlaceGlobal();
			EnableLefeinShortcut((bool)flags.LefeinShortcut);
			EnableGaiaShortcut((bool)flags.GaiaShortcut);
			MoveGaiaItemShop((bool)flags.MoveGaiaItemShop && (bool)flags.GaiaShortcut, rng);
			MoveGaiaClinic((bool)flags.MoveGaiaClinic && (bool)flags.GaiaShortcut, rng);
			EnableLefeinSuperStore((bool)flags.LefeinSuperStore && (flags.ShopKillMode_White == ShopKillMode.None && flags.ShopKillMode_Black == ShopKillMode.None), flags.NoOverworld);
			ConfusedOldMen((bool)flags.ConfusedOldMen, rng);

			// Dungeons, disable if dd is enabled
			if (flags.GameMode != GameModes.DeepDungeon)
			{
				MoveToFBats((bool)flags.MoveToFBats);
				EnableTitansTrove((bool)flags.TitansTrove);
				ShuffleOrdeals((bool)flags.OrdealsPillars, rng, teleporters);
				SkyCastle4FMode(flags.SkyCastle4FMazeMode, rng);
				BahamutB1Encounters((bool)flags.MapHallOfDragons, formations);
				DragonsHoard((bool)flags.MapDragonsHoard);
				MermaidPrison((bool)flags.MermaidPrison);
			}
		}

		private void MoveToFBats(bool movebats)
		{
			if (!movebats)
			{
				return;
			}
			mapObjects[(int)MapIndex.TempleOfFiends].MoveNpc(2, 0x0C, 0x0D, false, false);
			mapObjects[(int)MapIndex.TempleOfFiends].MoveNpc(3, 0x1D, 0x0B, false, false);
			mapObjects[(int)MapIndex.TempleOfFiends].MoveNpc(4, 0x1A, 0x19, false, false);
			mapObjects[(int)MapIndex.TempleOfFiends].MoveNpc(5, 0x0F, 0x18, false, false);
			mapObjects[(int)MapIndex.TempleOfFiends].MoveNpc(6, 0x14, 0x0C, false, false);
		}

		private void ConfusedOldMen(bool confuse, MT19337 rng)
		{
			if (!confuse)
			{
				return;
			}
			List<(byte, byte)> coords = new List<(byte, byte)> {
				( 0x2A, 0x0A ), ( 0x28, 0x0B ), ( 0x26, 0x0B ), ( 0x24, 0x0A ), ( 0x23, 0x08 ), ( 0x23, 0x06 ),
				( 0x24, 0x04 ), ( 0x26, 0x03 ), ( 0x28, 0x03 ), ( 0x28, 0x04 ), ( 0x2B, 0x06 ), ( 0x2B, 0x08 )
			};
			coords.Shuffle(rng);

			List<int> sages = Enumerable.Range(0, 12).ToList(); // But the 12th Sage is actually id 12, not 11.
			sages.ForEach(sage => mapObjects[(int)MapIndex.CrescentLake].MoveNpc(sage < 11 ? sage : 12, coords[sage].Item1, coords[sage].Item2, false, false));
		}

		private void FlipMaps(Flags flags, MT19337 rng)
		{
			var mapFlipper = new FlippedMaps(rom, this, flags, teleporters, rng);
			VerticalFlippedMaps = mapFlipper.VerticalFlipStep1();

			if ((bool)flags.ReversedFloors && (flags.GameMode == GameModes.Standard)) new ReversedFloors(rom, this, rng, teleporters, VerticalFlippedMaps).Work((bool)flags.ProcgenEarth);

			if ((bool)flags.VerticallyFlipDungeons) mapFlipper.VerticalFlipStep2();

			if ((bool)flags.FlipDungeons)
			{
				HorizontalFlippedMaps = mapFlipper.HorizontalFlip(rng, this, teleporters);
			}
		}

		private void EnableTitansTrove(bool movetitan)
		{
			if (!movetitan)
			{
				return;
			}
			mapObjects[(int)MapIndex.TitansTunnel].MoveNpc(0, 4, 8, false, true); // Move the Titan
			maps[(int)MapIndex.TitansTunnel][9, 3] = 0x3F; // Block the tunnel
		}

		private void EnableLefeinShops(bool lefeinshop)
		{
			if (!lefeinshop)
			{
				return;
			}
			var lefein = maps[(byte)MapIndex.Lefein];
			lefein[0x05, 0x11] = 0x25; // Inn Sign
			lefein[0x06, 0x11] = 0x71; // Crescent Lake Inn
			lefein[0x05, 0x15] = 0x1A; // Clinic Sign
			lefein[0x06, 0x15] = 0x65; // Crescent Lake Clinic
		}

		private void EnableMelmondClinic(bool melmondclinic)
		{
			if (!melmondclinic)
			{
				return;
			}
			var melmond = maps[(byte)MapIndex.Melmond];
			melmond[0x09, 0x1A] = 0x17; // Roof top
			melmond[0x09, 0x1B] = 0x17;
			melmond[0x09, 0x1C] = 0x17;
			melmond[0x0A, 0x1A] = 0x18; // Roof middle
			melmond[0x0A, 0x1B] = 0x1A; // Clinic sign
			melmond[0x0A, 0x1C] = 0x18;
			melmond[0x0A, 0x1D] = 0x01; // Full shadow
			melmond[0x0B, 0x1A] = 0x1D; // Building front, two windows
			melmond[0x0B, 0x1B] = 0x65; // Crescent Lake clinic
			melmond[0x0B, 0x1C] = 0x1D;
			melmond[0x0B, 0x1D] = 0x02; // Corner shadow
		}

		internal Dictionary<byte, MapLocation> ShuffledShopLocations { get; } = new();

		private sealed class TownShopShuffle(StandardMaps maps, MT19337 rng)
		{
			private readonly List<(MapLocation town, int x, int y)> globalLocations = [];
			private readonly List<(byte sign, byte door)> globalShops = [];

			public void AddTown(TownShopShuffleMode mode, MapLocation town, List<(byte sign, byte door)> shops, List<(int x, int y)> locations)
			{
				// Entrance shuffle assigns guaranteed cures by the original item shop index.
				bool keepItemShop = maps.flags.Shops == true && maps.flags.ImmediatePureAndSoftRequired == true;
				foreach (var shop in shops)
				{
					if (mode == TownShopShuffleMode.Local || (keepItemShop && shop.sign == (byte)Tile.TownSignItem))
					{
						var (x, y) = locations.SpliceRandom(rng);
						PlaceShop(town, x, y, shop);
					}
					else
					{
						globalShops.Add(shop);
					}
				}

				if (mode == TownShopShuffleMode.Global)
				{
					// Every remaining building is eligible, including previously empty ones.
					globalLocations.AddRange(locations.Select(pos => (town, pos.x, pos.y)));
				}
			}

			public void PlaceGlobal()
			{
				foreach (var shop in globalShops)
				{
					var (town, x, y) = globalLocations.SpliceRandom(rng);
					PlaceShop(town, x, y, shop);
					maps.ShuffledShopLocations[shop.door] = town;
				}
			}

			private void PlaceShop(MapLocation town, int x, int y, (byte sign, byte door) shop)
			{
				var map = maps[ItemLocations.MapLocationToMapIndex[town]].Map;
				map[y, x] = shop.sign;
				map[y + 1, x] = shop.door;
				map[y + 2, x] = (byte)(town == MapLocation.Elfland ? Tile.TownGrass2 : Tile.TownStonePath2);
			}
		}

		private void ShuffleConeria(TownShopShuffleMode mode, bool blightedConeriaTown, TownShopShuffle shuffle)
		{
			if (mode == TownShopShuffleMode.None)
			{
				return;
			}

			// weapon, armor, white, black, inn
			List<(byte sign, byte door)> shopTiles = [(33, 30), (34, 67), (35, 79), (36, 89), (37, 109)];

			// prep coordinates
			List<(int x, int y)> roofTiles = [(11, 9), (6, 9), (7, 3), (3, 3)];
			List<(int x, int y)> wallTiles = [(10, 10), (5, 10), (6, 4), (2, 4), (10, 17), (10, 18)];

			List<(int x, int y)> validLocations =
			[
				(3, 3),
				(7, 3),
				(5, 9),
				(6, 9),
				(10, 9),
				(11, 9),
				(10, 17),
				(11, 17),
				(12, 17),
			];

			// we can add the item shop and the clinic and a few more potential locations if coneria hasn't been attacked by vampire
			if (!blightedConeriaTown)
			{
				shopTiles.Add((32, 119)); // Item Shop
				shopTiles.Add((26, 99)); // Clinic

				// Item Shop
				roofTiles.Add((27, 9));
				wallTiles.Add((26, 10));

				// Clinic
				roofTiles.Add((24, 3));
				wallTiles.Add((23, 4));

				validLocations.AddRange(
				[
					(24, 3),
					(27, 9),
				]);
			}

			// wipe the map first
			foreach (var (x, y) in roofTiles)
			{
				maps[(int)MapIndex.ConeriaTown][y, x] = 0x18;
			}

			foreach (var coord in wallTiles)
			{
				maps[(int)MapIndex.ConeriaTown].Put(coord, [Blob.FromHex("1D1D1D")]);
			}

			shuffle.AddTown(mode, MapLocation.Coneria, shopTiles, validLocations);
		}

		private void ShufflePravoka(TownShopShuffleMode mode, bool blightedPravoka, TownShopShuffle shuffle)
		{
			if (mode == TownShopShuffleMode.None)
			{
				return;
			}

			// weapon, armor, white, black, inn
			List<(byte sign, byte door)> shopTiles = [(0x21, 0x1F), (0x22, 0x44), (0x23, 0x50), (0x24, 0x5A), (0x25, 0x6E)];

			// prep coordinates
			List<(int x, int y)> roofTiles = [(0x1F, 0x12), (0x0F, 0x12), (0x21, 0x04), (0x23, 0x10)];
			List<(int x, int y)> wallTiles = [(0x1E, 0x13), (0x0E, 0x13), (0x20, 0x05), (0x22, 0x11)];
			List<(int x, int y)> highWallTiles = [(0x13, 0x03)];

			List<(int x, int y)> validLocations =
			[
				(17, 3),
				(18, 3),
				(19, 3),
				(20, 3),
				(21, 3),
				(3, 4),
				(4, 4),
				(5, 4),
				(6, 4),
				(26, 4),
				(27, 4),
				(28, 4),
				(33, 4),
				(11, 6),
				(12, 6),
				(13, 6),
				(32, 9),
				(33, 9),
				(8, 11),
				(9, 11),
				(4, 12),
				(11, 13),
				(12, 13),
				(13, 13),
				(27, 14),
				(32, 14),
				(33, 14),
				(35, 16),
				(3, 18),
				(8, 18),
				(15, 18),
				(25, 18),
				(31, 18),
				(10, 20),
				(11, 20),
				(12, 20),
				(28, 21),
				(33, 22),
				(34, 22),
				(11, 25),
				(12, 25),
				(13, 25),
				(24, 25),
				(25, 25),
				(26, 25),
				(4, 27),
				(5, 27),
				(6, 27),
				(31, 27),
				(32, 27),
			];

			// we can add the item shop and the clinic and a few more potential locations if pravoka hasn't been attacked by vampire
			if (!blightedPravoka)
			{
				shopTiles.Add((0x20, 0x78)); // Item Shop
				shopTiles.Add((0x1A, 0x68)); // Clinic

				// Item Shop
				roofTiles.Add((0x05, 0x016));
				wallTiles.Add((0x04, 0x17));

				// Clinic
				highWallTiles.Add((0x1A, 0x09));
				maps[(int)MapIndex.Pravoka][0x08, 0x1A] = 0x1B;

				validLocations.AddRange(
				[
					(5, 22),
					(25, 9),
					(26, 9),
					(27, 9),
				]);
			}

			// wipe the map first
			foreach (var (x, y) in roofTiles)
			{
				maps[(int)MapIndex.Pravoka][y, x] = 0x18;
			}

			foreach (var coord in wallTiles)
			{
				maps[(int)MapIndex.Pravoka].Put(coord, [Blob.FromHex("1D1D1D")]);
			}

			foreach (var coord in highWallTiles)
			{
				maps[(int)MapIndex.Pravoka].Put(coord, [Blob.FromHex("1D"), Blob.FromHex("16")]);
			}

			shuffle.AddTown(mode, MapLocation.Pravoka, shopTiles, validLocations);
		}

		private void ShuffleElfland(TownShopShuffleMode mode, bool blightedElfland, TownShopShuffle shuffle)
		{
			if (mode == TownShopShuffleMode.None)
			{
				return;
			}

			// weapon, armor, white, black, inn
			List<(byte sign, byte door)> shopTiles = [(33, 38), (34, 69), (35, 81), (36, 91), (35, 84), (36, 94), (37, 111)];

			// prep coordinates
			List<(int x, int y)> roofTiles = [(35, 28), (12, 26), (28, 13), (28, 18), (13, 3), (2, 3), (36, 19)];
			List<(int x, int y)> wallTiles = [(34, 29), (11, 27), (27, 14), (27, 19), (12, 4), (1, 4), (35, 20)];

			List<(int x, int y)> validLocations =
			[
				(2, 3),
				(13, 3),
				(28, 13),
				(28, 18),
				(12, 26),
				(35, 28),
				(36, 19),
				(37, 19),
				(38, 19),
				(39, 19),
			];

			// we can add the item shop and the clinic and a few more potential locations if elfland hasn't been attacked by vampire
			if (!blightedElfland)
			{
				shopTiles.Add((32, 121)); // Item Shop
				shopTiles.Add((26, 100)); // Clinic

				// Item Shop
				roofTiles.Add((16, 15));
				wallTiles.Add((15, 16));

				// Clinic
				roofTiles.Add((22, 22));
				maps[(int)MapIndex.Elfland][24, 22] = 29;

				validLocations.AddRange(
				[
					(16, 15),
					(22, 23),
				]);
			}

			// wipe the map first
			foreach (var (x, y) in roofTiles)
			{
				maps[(int)MapIndex.Elfland][y, x] = 0x18;
			}

			foreach (var coord in wallTiles)
			{
				maps[(int)MapIndex.Elfland].Put(coord, [Blob.FromHex("1D1D1D")]);
			}

			shuffle.AddTown(mode, MapLocation.Elfland, shopTiles, validLocations);
		}

		private void ShuffleMelmond(TownShopShuffleMode mode, bool melmondclinic, TownShopShuffle shuffle)
		{
			if (mode == TownShopShuffleMode.None)
			{
				return;
			}

			// weapon, armor, white, black, inn
			List<(byte sign, byte door)> shopTiles = [(33, 45), (34, 70), (35, 82), (36, 92), (37, 112)];

			// prep coordinates
			List<(int x, int y)> roofTiles = [(20, 10), (15, 2), (15, 18), (20, 23)];
			List<(int x, int y)> wallTiles = [(19, 11), (14, 3), (14, 19), (19, 24), (9, 12), (8, 13)];

			List<(int x, int y)> validLocations =
			[
				(15, 2),
				(20, 10),
				(8, 12),
				(9, 12),
				(10, 12),
				(15, 18),
				(20, 23),
			];

			if (melmondclinic)
			{
				shopTiles.Add((0x1A, 0x65)); // Clinic

				roofTiles.Add((27, 10));
				wallTiles.Add((26, 11));

				validLocations.AddRange(
				[
					(27, 10),
				]);
			}

			// wipe the map first
			foreach (var (x, y) in roofTiles)
			{
				maps[(int)MapIndex.Melmond][y, x] = 0x18;
			}

			foreach (var coord in wallTiles)
			{
				maps[(int)MapIndex.Melmond].Put(coord, [Blob.FromHex("1D1D1D")]);
			}

			shuffle.AddTown(mode, MapLocation.Melmond, shopTiles, validLocations);
		}

		private void ShuffleCrescentLake(TownShopShuffleMode mode, bool blightedCrescentLake, TownShopShuffle shuffle)
		{
			if (mode == TownShopShuffleMode.None)
			{
				return;
			}

			// weapon, armor, white, black, inn
			List<(byte sign, byte door)> shopTiles = [(33, 54), (34, 73), (35, 83), (36, 93), (37, 113)];

			// prep coordinates
			List<(int x, int y)> roofTiles = [(4, 4), (5, 11), (13, 3), (17, 3)];
			List<(int x, int y)> wallTiles = [(3, 5), (4, 12), (12, 4), (16, 4), (9, 18), (10, 18), (9, 19), (10, 19)];

			List<(int x, int y)> validLocations =
			[
				(4, 4),
				(13, 3),
				(17, 3),
				(5, 11),
				(10, 18),
				(11, 18),
			];

			// we can add the item shop and the clinic and a few more potential locations if crescentlake hasn't been attacked by vampire
			if (!blightedCrescentLake)
			{
				shopTiles.Add((0x20, 122)); // Item Shop
				shopTiles.Add((0x1A, 101)); // Clinic

				// Item Shop
				roofTiles.Add((4, 17));
				wallTiles.Add((3, 18));

				// Clinic
				roofTiles.Add((15, 12));
				wallTiles.Add((14, 13));

				validLocations.AddRange(
				[
					 (4, 17),
					 (15, 12),
				]);
			}

			// wipe the map first
			foreach (var (x, y) in roofTiles)
			{
				maps[(int)MapIndex.CrescentLake][y, x] = 0x18;
			}

			foreach (var coord in wallTiles)
			{
				maps[(int)MapIndex.CrescentLake].Put(coord, [Blob.FromHex("1D1D1D")]);
			}

			shuffle.AddTown(mode, MapLocation.CrescentLake, shopTiles, validLocations);
		}

		private void ShuffleOnrac(TownShopShuffleMode mode, bool blightedOnrac, TownShopShuffle shuffle)
		{
			if (mode == TownShopShuffleMode.None)
			{
				return;
			}

			// white, black, inn
			List<(byte sign, byte door)> shopTiles = [(0x23, 87), (0x24, 97), (0x25, 115)];

			// prep coordinates
			List<(int x, int y)> wallTiles = [(5, 19), (5, 20), (18, 20), (20, 20), (24, 20), (26, 20)];
			List<(int x, int y)> roofTiles = [];
			List<(int x, int y)> highWallTiles = [(20, 19), (26, 19)];

			List<(int x, int y)> validLocations =
			[
				(3, 21),
				(6, 19),
				(9, 21),
				(19, 19),
				(20, 19),
				(21, 19),
				(25, 19),
				(26, 19),
				(27, 19),
			];

			// we can add the item shop and the clinic and a few more potential locations if onrac hasn't been attacked by vampire
			if (!blightedOnrac)
			{
				shopTiles.Add((0x20, 124)); // Item Shop
				shopTiles.Add((0x1A, 103)); // Clinic

				// Item Shop
				roofTiles.Add((6, 5));
				wallTiles.Add((5, 6));

				// Clinic
				highWallTiles.Add((17, 5));
				wallTiles.Add((16, 7));

				validLocations.AddRange(
				[
					(6, 5),
					(17, 6),
				]);
			}

			// wipe the map first
			foreach (var (x, y) in roofTiles)
			{
				maps[(int)MapIndex.Onrac][y, x] = 0x18;
			}

			foreach (var coord in wallTiles)
			{
				maps[(int)MapIndex.Onrac].Put(coord, [Blob.FromHex("1D1D1D")]);
			}

			foreach (var (x, y) in highWallTiles)
			{
				maps[(int)MapIndex.Onrac][y, x] = 27;
			}

			shuffle.AddTown(mode, MapLocation.Onrac, shopTiles, validLocations);
		}

		private void ShuffleGaia(TownShopShuffleMode mode, bool blightedGaia, TownShopShuffle shuffle)
		{
			if (mode == TownShopShuffleMode.None)
			{
				return;
			}

			// weapon, armor, white, black, inn
			List<(byte sign, byte door)> shopTiles = [(33, 62), (34, 74), (35, 85), (36, 95), (35, 86), (36, 96), (37, 114)];

			// prep coordinates
			List<(int x, int y)> roofTiles = [(19, 51), (25, 51), (47, 51), (56, 51), (37, 39), (39, 39)];
			List<(int x, int y)> wallTiles = [(18, 52), (21, 52), (24, 52), (32, 52), (46, 52), (54, 52), (55, 52), (36, 40), (38, 40)];

			maps[(int)MapIndex.Gaia][51, 33] = 28;
			List<(int x, int y)> highWallTiles = [];

			List<(int x, int y)> validLocations =
			[
				(19, 51),
				(20, 51),
				(21, 51),
				(22, 51),
				(23, 51),
				(24, 51),
				(25, 51),
				(31, 51),
				(32, 51),
				(33, 51),
				(34, 51),
				(35, 51),
				(47, 51),
				(48, 51),
				(55, 51),
				(56, 51),
				(37, 39),
				(38, 39),
				(39, 39),
			];

			// we can add the item shop and the clinic and a few more potential locations if pravoka hasn't been attacked by vampire
			if (!blightedGaia)
			{
				shopTiles.Add((32, 123)); // Item Shop
				shopTiles.Add((26, 102)); // Clinic

				// Item Shop
				roofTiles.Add((11, 34));
				wallTiles.Add((11, 35));

				// Clinic
				highWallTiles.Add((22, 15));
				wallTiles.Add((20, 17));
				wallTiles.Add((21, 17));
				wallTiles.Add((22, 17));

				validLocations.AddRange(
				[
					(12, 34),
					(21, 16),
					(22, 16),
					(23, 16),
				]);
			}

			// wipe the map first
			foreach (var (x, y) in roofTiles)
			{
				maps[(int)MapIndex.Gaia][y, x] = 0x18;
			}

			foreach (var coord in wallTiles)
			{
				maps[(int)MapIndex.Gaia].Put(coord, [Blob.FromHex("1D1D1D")]);
			}

			foreach (var (x, y) in highWallTiles)
			{
				maps[(int)MapIndex.Gaia][y, x] = 27;
			}

			shuffle.AddTown(mode, MapLocation.Gaia, shopTiles, validLocations);
		}

		private void ShuffleLefein(TownShopShuffleMode mode, bool blightedLefein, TownShopShuffle shuffle)
		{
			if (mode == TownShopShuffleMode.None)
			{
				return;
			}

			// weapon, armor, white, black, inn
			List<(byte sign, byte door)> shopTiles = [];
			List<(int x, int y)> roofTiles = [];
			List<(int x, int y)> wallTiles = [];

			List<(int x, int y)> validLocations =
				[
					(5, 5),
					(9, 5),
					(10, 5),
					(11, 5),
					(12, 5),
					(13, 5),
					(17, 5),
					(21, 5),
					(25, 5),
					(29, 5),
					(33, 5),
				];

			if (!(bool)flags.LefeinSuperStore)
			{
				shopTiles.Add((35, 88));
				shopTiles.Add((36, 98));

				// prep coordinates
				roofTiles.Add((53, 2));
				roofTiles.Add((54, 2));
				roofTiles.Add((55, 2));
				roofTiles.Add((56, 2));

				wallTiles.Add((53, 3));
				wallTiles.Add((54, 3));

				validLocations.AddRange(
				[
					(54, 2),
					(55, 2),
				]);
			}

			if ((bool)flags.LefeinShops)
			{
				shopTiles.Add((0x25, 0x71)); // Inn
				shopTiles.Add((0x1A, 0x65)); // Clinic

				// Inn
				roofTiles.Add((17, 5));
				wallTiles.Add((16, 6));

				// Clinic
				roofTiles.Add((21, 5));
				wallTiles.Add((20, 6));
			}

			// we can add the item shop and the clinic and a few more potential locations if pravoka hasn't been attacked by vampire
			// if (!blightedLefein)
			// {
			// shopTiles.Add((0x1A, 0x65)); // Clinic
			// shopTiles.Add((0x25, 0x71)); // Inn

			// Clinic
			// highWallTiles.Add((0x1A, 0x09));
			// maps[(int)MapIndex.Lefein][0x08, 0x1A] = 0x1B;

			// Item Shop
			// roofTiles.Add((0x05, 0x016));
			// wallTiles.Add((0x04, 0x17));

			// validLocations.AddRange(new List<(int x, int y)>
			// {
			// (0x04, 0x1B),
			// (0x05, 0x16),
			// (0x0C, 0x19),
			// (0x19, 0x12),
			// (0x1A, 0x09),
			// (0x20, 0x09),
			// });
			// }

			// wipe the map first
			foreach (var (x, y) in roofTiles)
			{
				maps[(int)MapIndex.Lefein][y, x] = 0x18;
			}

			foreach (var coord in wallTiles)
			{
				maps[(int)MapIndex.Lefein].Put(coord, [Blob.FromHex("1D1D1D")]);
			}

			// foreach (var coord in highWallTiles)
			// {
			// maps[(int)MapIndex.Lefein].Put(coord, new List<Blob> { Blob.FromHex("1D"), Blob.FromHex("16") }.ToArray());
			// }

			shuffle.AddTown(mode, MapLocation.Lefein, shopTiles, validLocations);
		}

		private void EnableLefeinShortcut(bool lefeinshortcut)
		{
			if (!lefeinshortcut)
			{
				return;
			}

			maps[(byte)MapIndex.Lefein][21, 23] = (byte)Tile.TownHorizonalBridge;
			maps[(byte)MapIndex.Lefein][21, 15] = (byte)Tile.TownHorizonalBridge;
		}

		private void EnableGaiaShortcut(bool gaiashortcut)
		{
			if (!gaiashortcut)
			{
				return;
			}
			// Place grass tiles, creating shortcut
			for (int x = 41; x <= 43; x++)
			{
				for (int y = 36; y <= 47; y++)
				{
					maps[(byte)MapIndex.Gaia][y, x] = (byte)Tile.TownGrass;
				}
			}
			for (int y = 44; y <= 47; y++)
			{
				maps[(byte)MapIndex.Gaia][y, 40] = (byte)Tile.TownGrass;
			}

			// Restore building shadow
			maps[(byte)MapIndex.Gaia][39, 41] = (byte)Tile.TownGrassShadow;
			maps[(byte)MapIndex.Gaia][40, 41] = (byte)Tile.TownGrassShadowDiagonal;

			// In the spirit of Gaia's original landscaping, add some trees
			// (Without these it looked like a too perfectly trimmed pathway)
			for (int y = 41; y <= 44; y++)
			{
				maps[(byte)MapIndex.Gaia][y, 43] = (byte)Tile.TownBushes;
			}
			maps[(byte)MapIndex.Gaia][36, 41] = (byte)Tile.TownTree;
			maps[(byte)MapIndex.Gaia][38, 43] = (byte)Tile.TownTree;
			maps[(byte)MapIndex.Gaia][45, 43] = (byte)Tile.TownTree;
			maps[(byte)MapIndex.Gaia][45, 40] = (byte)Tile.TownBushes;
			maps[(byte)MapIndex.Gaia][46, 40] = (byte)Tile.TownTree;
		}

		public void MoveGaiaItemShop(bool movegaiaitemshop, MT19337 rng)
		{
			if (!movegaiaitemshop)
			{
				return;
			}
			// Top left corner of original Item Shop Location
			const int yItemShop = 33;
			const int xItemShop = 10;

			// How much to move it
			int yDisplacement = 11;
			int xDisplacement = 33;

			// place a tree in the old Item Shop grid first, it often looks better in the moved location
			maps[(byte)MapIndex.Gaia][yItemShop, xItemShop + 4] = (byte)Tile.TownTree;

			// something to put in place of the old item shop
			var replacementTileOptions = new List<Tile> { Tile.TownWaterway, Tile.TownFlowers, Tile.TownGrass, Tile.TownStonePath, Tile.TownSand, Tile.TownTomb1, Tile.TownTree };
			Tile replacementTile = replacementTileOptions.PickRandom(rng);

			for (int y = yItemShop; y <= yItemShop + 3; y++)
			{
				for (int x = xItemShop; x <= xItemShop + 4; x++)
				{
					// lift and shift
					maps[(byte)MapIndex.Gaia][y + yDisplacement, x + xDisplacement] = maps[(byte)MapIndex.Gaia][y, x];
					maps[(byte)MapIndex.Gaia][y, x] = (byte)replacementTile;
				}
			}
		}

		public void MoveGaiaClinic(bool movegaiaclinic, MT19337 rng)
		{
			if (!movegaiaclinic)
			{
				return;
			}
			// Top left corner of original clinic Location
			const int yClinic = 14;
			const int xClinic = 20;

			// How much to move it
			int yDisplacement = 24;
			int xDisplacement = 4;

			// remove shadows
			maps[(byte)MapIndex.Gaia][yClinic + 2, xClinic + 5] = 0x0;
			maps[(byte)MapIndex.Gaia][yClinic + 3, xClinic + 5] = 0x0;

			// something to put in place of the old item shop
			var replacementTileOptions = new List<Tile> { Tile.TownWaterway, Tile.TownFlowers, Tile.TownGrass, Tile.TownStonePath, Tile.TownSand, Tile.TownTomb1, Tile.TownTree };
			Tile replacementTile = replacementTileOptions.PickRandom(rng);

			for (int y = yClinic; y <= yClinic + 3; y++)
			{
				for (int x = xClinic; x <= xClinic + 4; x++)
				{
					// lift and shift
					maps[(byte)MapIndex.Gaia][y + yDisplacement, x + xDisplacement] = maps[(byte)MapIndex.Gaia][y, x];
					maps[(byte)MapIndex.Gaia][y, x] = (byte)replacementTile;
				}
			}
		}

		public void EnableLefeinSuperStore(bool lefeinsuperstore, bool nooverworld)
		{
			if (!lefeinsuperstore)
			{
				return;
			}
			// define
			List<Blob> superStore = new List<Blob>
			{
				//              1 2 3 4 WM 5 6 7 8  XX  1 2 3 4 BM 5 6 7 8
				Blob.FromHex("171717171717171717171700171717171717171717171700"),
				Blob.FromHex("181818181823181818181801181818181824181818181801"),
				Blob.FromHex("1D4F5051541D525357581D021D595A5B5E1D5C5D61621D02"),
			};
			// place
			maps[(int)MapIndex.Lefein].Put((0x28, 0x01), superStore.ToArray());
			// cleanup (removes single tree)
			maps[(int)MapIndex.Lefein][0x00, 0x34] = (byte)Tile.TownGrass;

			if (nooverworld)
			{
				maps[(int)MapIndex.Lefein][0x01, 0x33] = (byte)Tile.TownTree;
				maps[(int)MapIndex.Lefein][0x01, 0x3F] = (byte)Tile.TownTree;
			}
		}

		private void SkyCastle4FMode(SkyCastle4FMazeMode mode, MT19337 rng)
		{
			if (mode == SkyCastle4FMazeMode.Vanilla)
			{
				return;
			}

			if (mode == SkyCastle4FMazeMode.Maze)
			{
				DoSkyCastle4FMaze(rng);
			}
			else if (mode == SkyCastle4FMazeMode.Teleporters)
			{
				ShuffleSkyCastle4F(rng);
			}
		}

		private void DoSkyCastle4FMaze(MT19337 rng)
		{
			var map = maps[(int)MapIndex.SkyPalace4F];
			var walls = Maze.DoSkyCastle4FMaze(rng);

			// We make two passes and do vertical walls, then horizontal walls, because it works
			// out nicely if we just let the horizontal wall tiles overwrite the vertical ones
			// at the corners.
			foreach (var wall in walls)
			{
				if (wall.one.Item.y == wall.two.Item.y) // vertical wall
				{
					int x;
					int y = 8 * wall.one.Item.y;
					byte tile;

					// The first item will always have the lower coordinate, unless it's a wraparound.
					if (wall.one.Item.x % 2 == 0)
					{
						x = 8 * wall.one.Item.x + 7;
						tile = 0x33;
					}
					else
					{
						x = (8 * wall.one.Item.x + 8) % 64;
						tile = 0x32;
					}

					for (int i = 0; i < 8; i++)
					{
						map[y + i, x] = tile;
					}
				}
			}

			foreach (var wall in walls)
			{
				if (wall.one.Item.x == wall.two.Item.x) // horizontal wall
				{
					int x = 8 * wall.one.Item.x;
					int y = (8 * wall.one.Item.y + 8) % 64;

					map[y, x] = 0x34;
					for (int i = 1; i < 7; i++)
						map[y, x + i] = 0x30;
					map[y, x + 7] = 0x35;
				}
			}

			ShuffleSkyCastle4F(rng);
		}

		private void ShuffleSkyCastle4F(MT19337 rng)
		{
			// Don't shuffle the return teleporter as Floor and Entrance shuffle might want to edit it.
			var map = maps[(byte)MapIndex.SkyPalace4F];
			var upTeleporter = (x: 0x23, y: 0x23);
			var dest = GetSkyCastleFloorTile(rng, map);
			map.SwapTiles(upTeleporter, dest);
		}

		private (int x, int y) GetSkyCastleFloorTile(MT19337 rng, Map map)
		{
			int x, y;
			do
			{
				x = rng.Between(0, 63);
				y = rng.Between(0, 63);

			} while (map[y, x] != 0x4B);

			return (x, y);
		}

		public void BahamutB1Encounters(bool hallofdragons, ZoneFormations zoneformations)
		{
			if (!hallofdragons)
			{
				return;
			}

			// Adds dragon-themed encounters to the long
			// hallway to Bahamut's room
			var formation = zoneformations[64 + (int)MapIndex.BahamutCaveB1];

			formation.Formations[0] = 0x2A + 0x80; // 2-4 Red D
			formation.Formations[1] = 0x30 + 0x80; // 3-4 Frost D
			formation.Formations[2] = 0x4B + 0x80; // 2-4 Zombie D
			formation.Formations[3] = 0x4E + 0x80; // 2-3 Blue D
			formation.Formations[4] = 0x59 + 0x80; // 2-4 Gas D
			formation.Formations[5] = 0x4E + 0x80; // 2-3 Blue D
			formation.Formations[6] = 0x59 + 0x80; // 2-4 Gas D
			formation.Formations[7] = 0x77; // Tiamat 1 (!)

			maps[(byte)MapIndex.BahamutCaveB1][1, 1] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][1, 2] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][1, 3] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][2, 1] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][2, 3] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][3, 1] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][3, 2] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][3, 3] = (byte)Tile.CardiaEncounters;
			for (int i = 4; i <= 0x32; i++)
			{
				maps[(byte)MapIndex.BahamutCaveB1][i, 2] = (byte)Tile.CardiaEncounters;
			}
			maps[(byte)MapIndex.BahamutCaveB1][0x33, 1] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][0x33, 2] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][0x33, 3] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][0x34, 1] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][0x34, 2] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][0x34, 3] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][0x35, 1] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][0x35, 3] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][0x36, 1] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][0x36, 2] = (byte)Tile.CardiaEncounters;
			maps[(byte)MapIndex.BahamutCaveB1][0x36, 3] = (byte)Tile.CardiaEncounters;
		}

		public void DragonsHoard(bool enable)
		{
			// Replaces the area around/behind Bahamut with
			// all the Cardia chests.  (Does not delete the
			// original chests, they will be linked)

			if (enable)
			{
				maps[(byte)MapIndex.BahamutCaveB2][1, 17] = (byte)Tile.CardiaCandles;
				maps[(byte)MapIndex.BahamutCaveB2][1, 18] = (byte)Tile.CardiaChest1;
				maps[(byte)MapIndex.BahamutCaveB2][1, 19] = (byte)Tile.CardiaChest2;
				maps[(byte)MapIndex.BahamutCaveB2][1, 20] = (byte)Tile.CardiaChest3;
				maps[(byte)MapIndex.BahamutCaveB2][1, 21] = (byte)Tile.CardiaChest4;
				maps[(byte)MapIndex.BahamutCaveB2][1, 22] = (byte)Tile.CardiaChest5;
				maps[(byte)MapIndex.BahamutCaveB2][1, 23] = (byte)Tile.CardiaChest6;
				maps[(byte)MapIndex.BahamutCaveB2][1, 24] = (byte)Tile.CardiaChest7;
				maps[(byte)MapIndex.BahamutCaveB2][1, 25] = (byte)Tile.CardiaCandles;

				maps[(byte)MapIndex.BahamutCaveB2][2, 17] = (byte)Tile.CardiaChest8;
				maps[(byte)MapIndex.BahamutCaveB2][2, 18] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][2, 19] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][2, 20] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][2, 21] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][2, 22] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][2, 23] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][2, 24] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][2, 25] = (byte)Tile.CardiaChest9;

				maps[(byte)MapIndex.BahamutCaveB2][3, 17] = (byte)Tile.CardiaCandles;
				maps[(byte)MapIndex.BahamutCaveB2][3, 18] = (byte)Tile.CardiaChest10;
				maps[(byte)MapIndex.BahamutCaveB2][3, 19] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][3, 20] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][3, 21] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][3, 22] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][3, 23] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][3, 24] = (byte)Tile.CardiaChest11;
				maps[(byte)MapIndex.BahamutCaveB2][3, 25] = (byte)Tile.CardiaCandles;

				maps[(byte)MapIndex.BahamutCaveB2][4, 17] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][4, 18] = (byte)Tile.CardiaCandles;
				maps[(byte)MapIndex.BahamutCaveB2][4, 19] = (byte)Tile.CardiaChest12;
				maps[(byte)MapIndex.BahamutCaveB2][4, 20] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][4, 21] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][4, 22] = (byte)Tile.CardiaFloor;
				maps[(byte)MapIndex.BahamutCaveB2][4, 23] = (byte)Tile.CardiaChest13;
				maps[(byte)MapIndex.BahamutCaveB2][4, 24] = (byte)Tile.CardiaCandles;
				maps[(byte)MapIndex.BahamutCaveB2][4, 25] = (byte)Tile.CardiaFloor;

				ItemLocations.Cardia1.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia2.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia3.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia4.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia5.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia6.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia7.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia8.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia9.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia10.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia11.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia12.ChangeMapLocation(MapLocation.BahamutCave2);
				ItemLocations.Cardia13.ChangeMapLocation(MapLocation.BahamutCave2);
			}
			else
			{
				// If the user enabled Dragon's hoard,
				// generated a seed, and then turned it off
				// again, the locations will remain changed.
				ItemLocations.Cardia1.ChangeMapLocation(MapLocation.Cardia6);
				ItemLocations.Cardia2.ChangeMapLocation(MapLocation.Cardia6);
				ItemLocations.Cardia3.ChangeMapLocation(MapLocation.Cardia6);
				ItemLocations.Cardia4.ChangeMapLocation(MapLocation.Cardia6);
				ItemLocations.Cardia5.ChangeMapLocation(MapLocation.Cardia6);
				ItemLocations.Cardia6.ChangeMapLocation(MapLocation.Cardia4);
				ItemLocations.Cardia7.ChangeMapLocation(MapLocation.Cardia4);
				ItemLocations.Cardia8.ChangeMapLocation(MapLocation.Cardia4);
				ItemLocations.Cardia9.ChangeMapLocation(MapLocation.Cardia2);
				ItemLocations.Cardia10.ChangeMapLocation(MapLocation.Cardia2);
				ItemLocations.Cardia11.ChangeMapLocation(MapLocation.Cardia2);
				ItemLocations.Cardia12.ChangeMapLocation(MapLocation.Cardia6);
				ItemLocations.Cardia13.ChangeMapLocation(MapLocation.Cardia6);
			}
		}

		public void MermaidPrison(bool enable)
		{
			if (enable)
			{
				for (int y = 0; y < 64; y++)
					for (int x = 0; x < 64; x++)
					{
						if (maps[(byte)MapIndex.SeaShrineB1][x, y] == (byte)Tile.Door) maps[(byte)MapIndex.SeaShrineB1][x, y] = (byte)Tile.DoorLocked;
					}

				// Have locked rooms draw inside NPCs, instead of outside NPCs
				rom.PutInBank(0x1F, 0xCEDE, new byte[] { 0x81 });
			}
		}

		private void DoProcgenWaterfall(Teleporters teleporters, MapObjects waterfallObjects, MT19337 rng)
		{

			MapRequirements reqs;
			MapGeneratorStrategy strategy;
			MapGenerator generator = new MapGenerator(flags);

			reqs = new MapRequirements
			{
				MapIndex = MapIndex.Waterfall,
				Rom = rom,
				MapObjects = waterfallObjects,
			};
			strategy = MapGeneratorStrategy.SpanningTree;
			CompleteMap waterfall = generator.Generate(rng, strategy, reqs);

			// Should add more into the reqs so that this can be done inside the generator.
			//teleporters.Waterfall.SetTeleporter(waterfall.Entrance);
			teleporters.OverworldTeleporters[OverworldTeleportIndex.Waterfall] = new TeleportDestination(teleporters.OverworldTeleporters[OverworldTeleportIndex.Waterfall], waterfall.Entrance);
			//overworldMap.PutOverworldTeleport(OverworldTeleportIndex.Waterfall, Teleporters.Waterfall);
			maps[(int)MapIndex.Waterfall].CopyFrom(waterfall.Map);
		}
	}
}
