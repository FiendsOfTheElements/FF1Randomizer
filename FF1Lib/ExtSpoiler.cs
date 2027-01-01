using FF1Lib.Sanity;

namespace FF1Lib
{
	public class ExtSpoiler
	{
		private static HashSet<int> LegendaryShopIndices = new HashSet<int>(new int[] { 6, 16, 7, 17, 66 });

		private FF1Rom rom;
		private SanityCheckerV2 checker;
		private ShopData shopData;
		private ItemNames itemsText;
		private List<IRewardSource> itemPlacement;
		private OverworldMap overworldMap;
		private PlacementContext incentivesData;
		private Overworld overworld;
		private GearPermissions weaponPermissions;
		private GearPermissions armorPermissions;
		private Flags flags;

		private SCLogic logic;
		private List<Weapon> weapons;
		private List<Armor> armors;
		private List<MagicSpell> magicSpells;

		public ExtSpoiler(FF1Rom _rom, SanityCheckerV2 _checker, ShopData _shopData, ItemNames _itemsText, List<IRewardSource> _itemPlacement, Overworld _overworld, PlacementContext _incentivesData, GearPermissions _weaponPermissions, GearPermissions _armorPermissions, Flags _flags)
		{
			rom = _rom;
			checker = _checker;
			shopData = _shopData;
			itemsText = _itemsText;
			itemPlacement = _itemPlacement;
			overworld = _overworld;
			overworldMap = _overworld.OverworldMap;
			incentivesData = _incentivesData;
			weaponPermissions = _weaponPermissions;
			armorPermissions = _armorPermissions;
			flags = _flags;

			logic = new SCLogic(rom, checker.Main, itemPlacement, overworld.Locations, flags, false);
			weapons = Weapon.LoadAllWeapons(rom, flags).ToList();
			armors = Armor.LoadAllArmors(rom, flags).ToList();
			magicSpells = rom.GetSpells();
		}

		public void WriteSpoiler()
		{
			WriteItemPlacementSpoiler();
			WriteClassSpoiler();
			WriteBlursingSpoiler();
			WriteBossSpoiler();
			WriteTrapTileSpoiler();
			WriteWeaponSpoiler();
			WriteArmorSpoiler();
			WriteSpellSpoiler();
			WriteShopSpoiler();
			if (flags.GameMode != GameModes.DeepDungeon)
			{
				WriteLocationInfoSpoiler();
			}
		}

		private void WriteBlursingSpoiler()
		{
			if (rom.ClassData.Blursings.Count == 0) return;

			static string Compact(string[] effects)
			{
				if (effects.Length == 0) return "-";
				var text = FF1Rom.ExpandEquipmentIcons(string.Join(", ", effects.Select(effect => effect.Trim())).Replace("@", " @").Replace("+ @", "+@"));
				return string.Join(" ", text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
			}

			Utilities.WriteSpoilerLine("Class blursings (bonuses | maluses)");
			Utilities.WriteSpoilerLine("----------------------------------------------------------------------------------------------------");
			foreach (var (gameClass, effects) in rom.ClassData.Blursings)
			{
				Utilities.WriteSpoilerLine($"{itemsText[0xF0 + (int)gameClass],-12}{Compact(effects.Bonuses)} | {Compact(effects.Maluses)}");
			}
			Utilities.WriteSpoilerLine("");
			Utilities.WriteSpoilerLine("");
		}

		private string EnemyName(int id)
		{
			var name = rom.EnemyText[id].Trim();
			return id is FF1Rom.Enemy.Lich2 or FF1Rom.Enemy.Kary2 or FF1Rom.Enemy.Kraken2 or FF1Rom.Enemy.Tiamat2
				? name + " II" : name;
		}

		private void WriteBossSpoiler()
		{
			static string Elements(SpellElement elements) => elements switch
			{
				SpellElement.None => "-",
				SpellElement.All => "All",
				_ => string.Concat("SPTDFILE".Where((letter, bit) => ((int)elements & (1 << bit)) != 0))
			};

			var skillNames = rom.ReadText(FF1Rom.EnemySkillTextPointerOffset, FF1Rom.EnemySkillTextPointerBase, FF1Rom.EnemySkillCount);
			var bosses = new List<int>(FF1Rom.Bosses) { FF1Rom.Enemy.Vampire };
			if (flags.FightBahamut == true && !flags.SpookyFlag && flags.RandomizeFormationEnemizer != true)
				bosses.Add(FF1Rom.Enemy.Ankylo);

			var final = FormationMembers(FF1Rom.ChaosFormationIndex).ToList();
			Utilities.WriteSpoilerLine($"Bosses (final fight: {FormatMembers(final)})");
			Utilities.WriteSpoilerLine("Elements: Status Poison Time Death Fire Ice Lightning Earth (initials) | AI chances: raw values");
			Utilities.WriteSpoilerLine("Boss           HP Hits Dmg Acc Crit Abs Eva MDef Mor    XP    GP  Weak | Resist | Touch");
			Utilities.WriteSpoilerLine("----------------------------------------------------------------------------------------------------");
			foreach (var id in bosses.Union(final.Select(m => m.Id)))
			{
				var enemy = new FF1Rom.EnemyInfo();
				enemy.decompressData(rom.Get(FF1Rom.EnemyOffset + id * FF1Rom.EnemySize, FF1Rom.EnemySize));
				var touch = enemy.AttackAilment == SpellStatus.None ? "-" : $"{enemy.AttackAilment} ({Elements(enemy.AttackElement)})";
				Utilities.WriteSpoilerLine($"{EnemyName(id),-11} {enemy.hp,5} {enemy.num_hits,4} {enemy.damage,3} {enemy.accuracy,3} {enemy.critrate,4} " +
					$"{enemy.absorb,3} {enemy.agility,3} {enemy.mdef,4} {enemy.morale,3} {enemy.exp,5} {enemy.gp,5}  " +
					$"{Elements(enemy.ElementalWeakness)} | {Elements(enemy.ElementalResist)} | {touch}");

				// The randomized scripts have not been written back to the ROM yet.
				if (enemy.AIscript == 0xFF) continue;
				var script = rom.EnemyScripts[enemy.AIscript];
				var spells = script.spell_list.Where(i => i != 0xFF).Select(i => magicSpells[i].Name.Trim());
				var skills = script.skill_list.Where(i => i != 0xFF).Select(i => skillNames[i].Trim());
				var actions = new List<string>();
				if (script.spell_chance > 0) actions.Add($"Spells ({script.spell_chance}): {string.Join(" ", spells)}");
				if (script.skill_chance > 0) actions.Add($"Skills ({script.skill_chance}): {string.Join(" ", skills)}");
				if (actions.Count > 0) Utilities.WriteSpoilerLine($"  AI {string.Join(" | ", actions)}");
			}
			Utilities.WriteSpoilerLine("");
			Utilities.WriteSpoilerLine("");
		}

		private IEnumerable<(int Id, int Min, int Max)> FormationMembers(byte encounter)
		{
			var formation = new FF1Rom.FormationInfo();
			int offset = FF1Rom.FormationDataOffset + (encounter & 0x7F) * FF1Rom.FormationDataSize;
			formation.decompressData(rom.Get(offset, FF1Rom.FormationDataSize));
			// The B side reuses the first two enemy IDs with its own quantity slots.
			bool sideB = (encounter & 0x80) != 0;
			for (int i = 0; i < (sideB ? 2 : 4); i++)
			{
				int slot = sideB ? i + 4 : i;
				if (formation.monMax[slot] > 0)
					yield return (formation.id[i], formation.monMin[slot], formation.monMax[slot]);
			}
		}

		private string FormatMembers(IEnumerable<(int Id, int Min, int Max)> members)
		{
			return string.Join(", ", members.Select(m =>
			{
				var count = m.Min == m.Max ? $"{m.Min}" : $"{m.Min}-{m.Max}";
				return $"{count}x {EnemyName(m.Id)}";
			}));
		}

		private void WriteTrapTileSpoiler()
		{
			Utilities.WriteSpoilerLine("Trap tile formations (map, x,y, #hex ID)");
			Utilities.WriteSpoilerLine("----------------------------------------------------------------------------------------------------");
			var tileSets = rom.Maps.MapTileSets;
			for (int i = 0; i < tileSets.Count; i++)
			{
				var map = rom.Maps[(MapIndex)i].Map;
				var tiles = rom.TileSetsData[(int)tileSets[i]].Tiles;
				var traps = map.Where(cell => tiles[cell.Value].IsNonBossTrapTileEx || tiles[cell.Value].IsBossTrapTile);
				foreach (var group in traps.GroupBy(cell => tiles[cell.Value].PropertyValue))
				{
					var positions = string.Join(" ", group.Select(cell => $"{cell.X},{cell.Y}"));
					Utilities.WriteSpoilerLine($"{(MapIndex)i} {positions}  {FormatMembers(FormationMembers(group.Key))}");
				}
			}
			Utilities.WriteSpoilerLine("");
			Utilities.WriteSpoilerLine("");
		}

		private void WriteWeaponSpoiler()
		{
			Utilities.WriteSpoilerLine("Weapon    Damage  Crit    Hit     Usability           Casting");
			Utilities.WriteSpoilerLine("----------------------------------------------------------------------------------------------------");

			foreach (var weapon in weapons)
			{
				var casting = "";
				if (weapon.SpellIndex != 0) casting = "casting: " + magicSpells[weapon.SpellIndex - 1].Name;

				Utilities.WriteSpoilerLine($"{weapon.Name.PadRight(8)}  +{weapon.Damage,2}      +{weapon.Crit,2}%    +{weapon.HitBonus,2}%    {GenerateSpoilerEquipPermission(weaponPermissions[weapon.Id]),17}  {casting}");
			}

			Utilities.WriteSpoilerLine("");
			Utilities.WriteSpoilerLine("");
		}

		private void WriteArmorSpoiler()
		{
			Utilities.WriteSpoilerLine("Armor     Type        Absorb  Weight  Usability          Casting         Resist");
			Utilities.WriteSpoilerLine("----------------------------------------------------------------------------------------------------");

			foreach (var armor in armors)
			{
				var casting = "";
				if (armor.SpellIndex != 0) casting = "casting: " + magicSpells[armor.SpellIndex - 1].Name;

				Utilities.WriteSpoilerLine($"{armor.Name.PadRight(8)}  {armor.Type.ToString().PadRight(10)}  +{armor.Absorb,2}     -{armor.Weight,3}%   {GenerateSpoilerEquipPermission(armorPermissions[armor.Id]),17}  {casting.PadRight(16)}{GetElementalResist((SpellElement)armor.ElementalResist)}");
			}

			Utilities.WriteSpoilerLine("");
			Utilities.WriteSpoilerLine("");
		}

		private string GetElementalResist(SpellElement elementalResist)
		{
			if (elementalResist == SpellElement.None) return "";
			if (elementalResist == SpellElement.All) return "All";

			var list = new List<SpellElement>();

			if (elementalResist.HasFlag(SpellElement.Earth)) list.Add(SpellElement.Earth);
			if (elementalResist.HasFlag(SpellElement.Lightning)) list.Add(SpellElement.Lightning);
			if (elementalResist.HasFlag(SpellElement.Ice)) list.Add(SpellElement.Ice);
			if (elementalResist.HasFlag(SpellElement.Fire)) list.Add(SpellElement.Fire);
			if (elementalResist.HasFlag(SpellElement.Death)) list.Add(SpellElement.Death);
			if (elementalResist.HasFlag(SpellElement.Time)) list.Add(SpellElement.Time);
			if (elementalResist.HasFlag(SpellElement.Poison)) list.Add(SpellElement.Poison);
			if (elementalResist.HasFlag(SpellElement.Status)) list.Add(SpellElement.Status);

			return string.Join(", ", list);
		}

		private void WriteSpellSpoiler()
		{
			Utilities.WriteSpoilerLine("Lv   Spell  Target  Acc   Usability          Routine       OOB  Element");
			Utilities.WriteSpoilerLine("----------------------------------------------------------------------------------------------------");

			foreach (var spell in magicSpells)
			{
				Utilities.WriteSpoilerLine($"{spell.Level}.{spell.Slot}  {spell.Name.PadRight(6)}  {spell.targeting.ToString().Substring(0, 4).PadRight(7)} {spell.accuracy.ToString().PadRight(3)} {GenerateSpellPermission(rom.SpellPermissions.PermissionsFor((SpellSlots)spell.Index)),17}  {spell.routine.ToString().PadRight(14)} {spell.oobSpellRoutine.ToString().PadRight(5)} {GetElementalResist((SpellElement)spell.elem)}");
			}

			Utilities.WriteSpoilerLine("");
			Utilities.WriteSpoilerLine("");
		}

		public string GenerateSpellPermission(List<Classes> usableClasses)
		{
			var description = "";
			for (int i = 0; i < 6; i++)
			{
				if (usableClasses.Contains((Classes)i))
					description += " " + rom.InfoClassAbbrev[i * 2];
				else if (usableClasses.Contains((Classes)i + 6))
					description += " " + rom.InfoClassAbbrev[i * 2 + 1];
				else
					description += "   ";
			}
			return description;
		}

		public string GenerateSpoilerEquipPermission(int classUsability)
		{
			var description = "";
			for (int i = 0; i < 6; i++)
			{
				if ((classUsability & rom.InfoClassEquipPerms[i * 2]) != 0)
					description += " " + rom.InfoClassAbbrev[i * 2];
				else if ((classUsability & rom.InfoClassEquipPerms[i * 2 + 1]) != 0)
					description += " " + rom.InfoClassAbbrev[i * 2 + 1];
				else
					description += "   ";
			}
			return description;
		}

		private void WriteClassSpoiler()
		{
			Utilities.WriteSpoilerLine("Name        HP   Str  Agi  Int  Vit  Lck  Mdef Hit    Promotes to");
			Utilities.WriteSpoilerLine("----------------------------------------------------------------------------------------------------");

			for (int i = 0; i < 6; i++)
			{
				ClassData c = rom.ClassData[(Classes)i];
				ClassData p = rom.ClassData[(Classes)i + 6];

				int VitForHealthUp = (c.VitGrowth.Where(x => x).Count() + c.VitStarting + 49 - c.VitGrowth.Where(x => x).Count() + c.VitStarting) / 2; // (Lv50 Vit + Lv 1 Vit) / 2 -> Average Vit


				Utilities.WriteSpoilerLine($"{rom.ItemsText[0xF0 + i],-12}{c.HpGrowth.Where(x => x).Count() * 20 + c.HpStarting + 49 * (VitForHealthUp / 4),4} {c.StrGrowth.Where(x => x).Count() + c.StrStarting + (49 - c.StrGrowth.Where(x => x).Count()) / 4,3}  " +
					$"{c.AgiGrowth.Where(x => x).Count() + c.AgiStarting + (49 - c.AgiGrowth.Where(x => x).Count()) / 4,3}  {c.IntGrowth.Where(x => x).Count() + c.IntStarting + (49 - c.IntGrowth.Where(x => x).Count()) / 4,3}  {c.VitGrowth.Where(x => x).Count() + c.VitStarting + (49 - c.VitGrowth.Where(x => x).Count()) / 4,3}  {c.LckGrowth.Where(x => x).Count() + c.LckStarting + (49 - c.LckGrowth.Where(x => x).Count()) / 4,3}  " +
					$"{c.MDefGrowth * 49 + c.MDefStarting,3}  {c.HitGrowth * 49 + c.HitStarting,3}   {rom.ItemsText[0xF0 + i + 6],-14}");
			}

			Utilities.WriteSpoilerLine("");
			Utilities.WriteSpoilerLine("");
		}

		private string ItemLabel(Item item) => item switch
		{
			Item.Floater when flags.NoOverworld => "SIGIL",
			Item.Canoe when flags.NoOverworld => "MARK",
			_ => item.ToString()
		};

		private void WriteItemPlacementSpoiler()
		{
			HashSet<Item> items = new HashSet<Item>(incentivesData.IncentiveItems.Concat(ItemLists.AllQuestItems).Concat(ItemLists.AllOrbs));
			if (flags.GuaranteedDefenseItem != GuaranteedDefenseItem.None && !(flags.ItemMagicMode == ItemMagicMode.None)) items.Add(Item.PowerRod);
			if (flags.GuaranteedPowerItem != GuaranteedPowerItem.None && !(flags.ItemMagicMode == ItemMagicMode.None)) items.Add(Item.PowerGauntlets);

			var sorted = logic.RewardSources.Where(r => items.Contains(r.RewardSource.Item)).ToList();
			sorted.Sort((SCLogicRewardSource lhs, SCLogicRewardSource rhs) => ItemLabel(lhs.RewardSource.Item).CompareTo(ItemLabel(rhs.RewardSource.Item)));

			// Start of the item spoiler log output.
			Utilities.WriteSpoilerLine("Item        Entrance  ->  Floor  ->  Source                             Requirements");
			Utilities.WriteSpoilerLine("----------------------------------------------------------------------------------------------------");

			sorted.ForEach(source =>
			{

				var overworldLocation = source.RewardSource.Entrance.ToString();
				var itemStr = ItemLabel(source.RewardSource.Item).PadRight(12);
				var locStr = $"{overworldLocation} -> {source.RewardSource.MapLocation} -> {source.RewardSource.Name} ".PadRight(60);
				var reqs = BuildRequirements(source);

				Utilities.WriteSpoilerLine($"{itemStr}{locStr}{reqs}");
			});

			Utilities.WriteSpoilerLine("");
			Utilities.WriteSpoilerLine("");
		}

		private string BuildRequirements(SCLogicRewardSource r)
		{
			var rule = GetRule(r);

			var result = string.Join(" OR ", rule.Select(inner => "(" + string.Join(" AND ", inner) + ")"));

			return result;
		}

		private List<List<string>> GetRule(SCLogicRewardSource r)
		{
			return r.Requirements.Select(l => GetRule(l)).ToList();
		}

		private List<string> GetRule(SCRequirements l)
		{
			var list = new List<string>();

			if (l.HasFlag(SCRequirements.Lute)) list.Add(Item.Lute.ToString());
			if (l.HasFlag(SCRequirements.Crown)) list.Add(Item.Crown.ToString());
			if (l.HasFlag(SCRequirements.Key)) list.Add(Item.Key.ToString());
			if (l.HasFlag(SCRequirements.Ruby)) list.Add(Item.Ruby.ToString());
			if (l.HasFlag(SCRequirements.Rod)) list.Add(Item.Rod.ToString());
			if (l.HasFlag(SCRequirements.Chime)) list.Add(Item.Chime.ToString());
			if (l.HasFlag(SCRequirements.Cube)) list.Add(Item.Cube.ToString());
			if (l.HasFlag(SCRequirements.Oxyale)) list.Add(Item.Oxyale.ToString());
			if (l.HasFlag(SCRequirements.Tnt)) list.Add(Item.Tnt.ToString());
			if (l.HasFlag(SCRequirements.Canoe)) list.Add(ItemLabel(Item.Canoe));
			if (l.HasFlag(SCRequirements.Floater)) list.Add(ItemLabel(Item.Floater));
			if (l.HasFlag(SCRequirements.Bridge)) list.Add(Item.Bridge.ToString());
			if (l.HasFlag(SCRequirements.Canal)) list.Add(Item.Canal.ToString());
			if (l.HasFlag(SCRequirements.Bottle)) list.Add(Item.Bottle.ToString());
			if (l.HasFlag(SCRequirements.Crystal)) list.Add(Item.Crystal.ToString());
			if (l.HasFlag(SCRequirements.Herb)) list.Add(Item.Herb.ToString());
			if (l.HasFlag(SCRequirements.Adamant)) list.Add(Item.Adamant.ToString());
			if (l.HasFlag(SCRequirements.Slab)) list.Add(Item.Slab.ToString());
			if (l.HasFlag(SCRequirements.Ship)) list.Add(Item.Ship.ToString());

			return list;
		}

		private void WriteLocationInfoSpoiler()
		{
			Utilities.WriteSpoilerLine("Location Info");
			Utilities.WriteSpoilerLine("----------------------------------------------------------------------------------------------------");

			if (flags.NoOverworld)
			{
				// All maps share one network. Use the merged routes from the starting castle,
				// since the same area can be a child of several different entrances.
				var start = checker.Main.Dungeons.First(d => d.OverworldTeleport == OverworldTeleportIndex.ConeriaCastle1);
				foreach (var map in start.PointsOfInterest.GroupBy(p => p.MapIndex))
				{
					Utilities.WriteSpoilerLine($"{map.Key}:");
					var destinations = map.Where(p => p.Type == SCPointOfInterestType.Tele)
						.Select(p => p.Teleport.TargetMap).Where(target => target != map.Key).Distinct().ToList();
					if (destinations.Count > 0) Utilities.WriteSpoilerLine($"\t-> {string.Join(", ", destinations)}");
					WriteLocationPoints(map.Key, map, "\t");
				}
			}
			else
			{
				foreach (var d in checker.Main.Dungeons)
				{
					Utilities.WriteSpoilerLine(d.OverworldTeleport.ToString() + ":");
					var entranceArea = d.Areas.FirstOrDefault(a => a != null && a.IsRoot);
					if (entranceArea != null) WriteLocationInfoSpoilerArea(entranceArea, "\t");
				}
			}

			Utilities.WriteSpoilerLine("");
			Utilities.WriteSpoilerLine("");
		}

		private void WriteLocationInfoSpoilerArea(SCArea area, string tab)
		{
			Utilities.WriteSpoilerLine(tab + area.Map.MapIndex);
			WriteLocationPoints(area.Map.MapIndex, area.PointsOfInterest, tab);
			foreach (var child in area.ChildAreas)
			{
				WriteLocationInfoSpoilerArea(child, tab + "\t");
			}
		}

		private string LocationRequirements(SCBitFlagSet requirements)
		{
			var text = requirements.ToString();
			if (!flags.NoOverworld) return text;

			return text.Replace(nameof(Item.Floater), ItemLabel(Item.Floater))
				.Replace(nameof(Item.Canoe), ItemLabel(Item.Canoe));
		}

		private void WriteLocationPoints(MapIndex map, IEnumerable<SCPointOfInterest> points, string tab)
		{
			foreach (var p in points)
			{
				switch (p.Type)
				{
					case SCPointOfInterestType.QuestNpc:
						if (logic.RewardSources.TryFind(r => r.RewardSource is NpcReward npc && npc.ObjectId == p.Npc.ObjectId, out var reward))
						{
							Utilities.WriteSpoilerLine($"{tab} - {map} - NPC - {reward.RewardSource.Name} - {GetItemName(reward.RewardSource.Item)} - {BuildRequirements(reward)}");
						}
						else
						{
							Utilities.WriteSpoilerLine($"{tab} - {map} - NPC - {p.Npc.ObjectId} - {LocationRequirements(p.BitFlagSet)}");
						}
						break;
					case SCPointOfInterestType.Orb:
						Utilities.WriteSpoilerLine($"{tab} - {map} - {p.Type} - {LocationRequirements(p.BitFlagSet)}");
						break;
					case SCPointOfInterestType.Shop:
						var shop = shopData.Shops.First(x => x.Index == p.ShopId - 1);
						Utilities.WriteSpoilerLine($"{tab} - {map} - {p.Type} - {shop.Type}.{shop.Location} - {LocationRequirements(p.BitFlagSet)}");
						break;
					case SCPointOfInterestType.Treasure:
						if (logic.RewardSources.TryFind(r => r.RewardSource.Address - 0x3100 == p.TreasureId, out var location))
						{
							Utilities.WriteSpoilerLine($"{tab} - {map} - {p.Type} - {location.RewardSource.Name} - {GetItemName(location.RewardSource.Item)} - {LocationRequirements(p.BitFlagSet)}");
						}
						break;
				}
			}
		}

		private string GetItemName(Item item)
		{
			switch (item)
			{
				case Item.Ship:
				case Item.Bridge:
				case Item.Canal:
				case Item.Canoe:
				case Item.Floater when flags.NoOverworld:
					return ItemLabel(item);
				default:
					return itemsText[(int)item];
			}
		}

		private void WriteShopSpoiler()
		{

			Utilities.WriteSpoilerLine("Type      Location        Level   Item");
			Utilities.WriteSpoilerLine("----------------------------------------------------------------------------------------------------");

			foreach (var s in shopData.Shops)
			{
				if (s.Type == ShopType.Inn || s.Type == ShopType.Clinic) continue;
				foreach (var e in s.Entries)
				{
					var location = s.Location.ToString();
					if (LegendaryShopIndices.Contains(s.Index)) location = "Legendary";

					int spellIndex = (int)e - FF1Rom.MagicNamesIndexInItemText;
					string level = spellIndex >= 0 && spellIndex < FF1Rom.MagicCount ? (spellIndex / 8 + 1).ToString() : "-";
					Utilities.WriteSpoilerLine($"{s.Type.ToString().PadRight(10)}{location.PadRight(16)}{level.PadRight(8)}{GetItemName(e)}");
				}
			}

			Utilities.WriteSpoilerLine("");
			Utilities.WriteSpoilerLine("");
		}
	}
}
