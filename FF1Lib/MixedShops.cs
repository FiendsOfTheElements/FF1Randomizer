using FF1Lib.Assembly;

namespace FF1Lib;

public partial class FF1Rom
{
	public void EnableMixedShops(Flags flags)
	{
		// Reuse the magic shop's separate purchase loop and list builder. Check each
		// patch against the next live instruction as well as PutInBank's 16 KiB limit.
		void Patch(int start, int end, string source)
		{
			var code = Assembler.Assemble(new BA(0x0E, start), $"Mixed shops {start:X4}", source);
			if (start + code.Length > end)
				throw new InvalidOperationException($"Mixed shop code at {start:X4} exceeds {end:X4}");
			PutInBank(0x0E, start, code);
		}

		var firstWeapon = flags.ExtConsumableSet == ExtConsumableSet.None ? Item.WoodenNunchucks : Item.IronHammer;

		// Keep shop_type intact for the sell inventory and removal routines.
		// MagicShop_AssertLearn also returns here on failure after popping its caller.
		Patch(0xA360, 0xA365, "JMP EnterShop_Equip");
		Patch(0xA3B9, 0xA3BC, "JMP MagicShop_Loop");
		Patch(0xA481, 0xA484, "JMP MagicShop_Loop");
		Patch(0xA365, 0xA380, """
			LDA shop_type
			CMP #2
			BCS @BuyOnly
			JSR ShopLoop_BuySellExit
			JMP $A3BC
		@BuyOnly:
			JSR ShopLoop_BuyExit
			BCS @Exit
			LDA cursor
			BNE @Exit
			JMP $A3C7
		@Exit:
			RTS
		""");

		// Share the five-row equipment list. Items retain the original checkout,
		// including the optional quantity and Archipelago patches at $A494.
		Patch(0xA3CF, 0xA3D4, "JMP $A380");
		Patch(0xA380, 0xA3AC, """
			JSR ShopSelectBuyItem
			BCS @Cancel
			JSR $A9E0
			BCS @Character
			JMP $A494
		@Character:
			JMP $A3D4
		@Cancel:
			JMP EquipShop_Loop
		""");

		// Enter after confirmation and affordability checks. Use the selected
		// character's four slots in the appropriate inventory. Only $A404 charges GP.
		Patch(0xA3ED, 0xA3F7, "JMP ShopSelectBuyMagic");
		Patch(0xA989, 0xA9C0, """
			LDA #$11
			LDX shop_curitem
			CPX #$B0
			BCC @Prompt
			LDA #$17
		@Prompt:
			JSR DrawShopDialogueBox
			JSR ShopLoop_CharNames
			BCC @Selected
			JMP EquipShop_Loop
		@Selected:
			LDA cursor
			ROR A
			ROR A
			ROR A
			AND #$C0
			STA shop_charindex
			LDA shop_curitem
			CMP #$B0
			BCC @Gear
			JSR MagicShop_AssertLearn
			LDA shop_spell
			STA ch_spells,X
			JMP $A404
		@Gear:
			JMP $A3F7
		""");

		// Replace the two spaces before the price with the level for spells.
		Patch(0xA87C, 0xA884, """
			LDA #$FF
			STA $0313,Y
			JSR $A9C0
		""");
		Patch(0xA9C0, 0xA9E0, """
			STA $0314,Y
			LDA item_box,X
			CMP #$B0
			BCC @Done
			SBC #$B0
			LSR A
			LSR A
			LSR A
			SEC
			ADC #$80
			STA $0314,Y
			LDA #$C6
			STA $0313,Y
		@Done:
			RTS
		""");

		// Return the highlighted ID, carry clear for shared inventory items.
		Patch(0xA9E0, 0xA9EF, $"""
			LDX cursor
			LDA item_box,X
			CMP #${(byte)firstWeapon:X2}
			RTS
		""");

		// The tavern patch relocates EquipShop_GiveItemToChar. We already set
		// shop_charindex, so replace its prologue and reuse both slot searches.
		int give = flags.RecruitmentMode == true ? 0x9C7D : 0xA61D;
		Patch(give, give + 14, $"""
			LDA shop_curitem
			CMP #$44
			BCS @Armor
			JMP ${give + 14:X4}
		@Armor:
			JMP ${give + 44:X4}
		""");

		if (flags.ShopInfo)
		{
			// Clear victory poses for consumables and check permissions by item ID.
			Patch(0x9506, 0x9510, """
				JSR $A9E0
				BCC $953E
				CMP #$B0
				BCS $9527
				NOP
			""");
			// Skip the gear description when a potion reuses a weapon ID.
			Patch(0x9630, 0x9635, """
				JSR $A9E0
				BCC $965D
			""");
		}
	}
}
