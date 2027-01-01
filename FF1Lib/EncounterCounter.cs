using FF1Lib.Assembly;
using RomUtilities;

namespace FF1Lib;

public partial class FF1Rom
{
	// The 15 map objects end at $6FEF. $6FF0-1 belong to the optional step PRNG.
	// Keep decimal digits outside the save/load buffer so continuing doesn't roll them back.
	// $6FF2-4 encounters, $6FF5 colon, $6FF6-9 steps, $6FFA/$6FFE initialization marker,
	// $6FFB-D displaced object index, replacement tile base and digit tile base.
	private void InstallEncounterCounter(Preferences preferences)
	{
		const int bank = 0x0F;
		void Install(int address, int end, string source)
		{
			var code = Assembler.Assemble(new BA(bank, address), "EncounterCounter", source);
			if (address + code.Length > end)
				throw new InvalidOperationException($"Encounter counter routine at {address:X4} exceeds allocated space.");
			PutInBank(bank, address, code);
		}

		// ExtendedGameStart runs once per reset. Return the original comparison for
		// Init.asm's own hard-reset logic. Hard resets always clear steps.
		PutInBank(bank, 0x801B, Blob.FromHex("2000A2EA"));
		Install(0xA200, 0xA240, $"""
			LDA $6FFA
			CMP #$A5
			BNE InitializeCounter
			LDA $6FFE
			CMP #$5A
			BEQ CheckReset
		InitializeCounter:
			LDA #$5A
			STA $6FFE
			LDA #$A5
			STA $6FFA
			JSR $A280
			JMP ClearCount
		CheckReset:
			LDA #$4D
			CMP $F9
			BEQ SoftResetCounter
			JSR $A280
			JMP {(preferences.ResetEncounterCountOnHardReset ? "ClearCount" : "ResetDone")}
		SoftResetCounter:
			JMP {(preferences.ResetEncounterCountOnSoftReset ? "ClearCount" : "ResetDone")}
		ClearCount:
			LDA #0
			STA $6FF2
			STA $6FF3
			STA $6FF4
		ResetDone:
			LDA #$4D
			CMP $F9
			RTS
		""");
		Install(0xA280, 0xA2A0, """
			LDA #0
			STA $6FF6
			STA $6FF7
			STA $6FF8
			STA $6FF9
			RTS
		""");

		// Both movement routines call BattleStepRNG only for eligible tiles. Leave
		// its implementation, traversal direction and the caller's rate check intact.
		PutInBank(0x1F, 0xC509, Blob.FromHex("2081FF"));
		PutInBank(0x1F, 0xCDC7, Blob.FromHex("2081FF"));
		PutInBank(0x1F, 0xFF81, CreateLongJumpTableEntry(bank, 0xA240));
		// Only random walking encounters select a formation from a domain.
		// Replace INC battlecounter / LDX battlecounter inside GetBattleFormation.
		PutInBank(0x1F, 0xC55E, Blob.FromHex("2087FFEA"));
		PutInBank(0x1F, 0xFF87, CreateLongJumpTableEntry(bank, 0xA24A));
		Install(0xA240, 0xA280, """
			LDX #7
			LDY #4
			JSR IncrementDigits
			JMP BattleStepRNG
		; $A24A is the second long jump target.
			LDX #2
			LDY #3
			JSR IncrementDigits
			JSR $A280
			INC battlecounter
			LDX battlecounter
			RTS
		IncrementDigits:
			INC $6FF2,X
			LDA $6FF2,X
			CMP #10
			BCC IncrementDone
			LDA #0
			STA $6FF2,X
			DEX
			DEY
			BNE IncrementDigits
			; Saturate at the display limit instead of resetting on overflow.
			; After carry, X is $FF for encounters or 3 for steps.
			LDY #3
			CPX #$FF
			BEQ Saturate
			INY
		Saturate:
			INX
			LDA #9
			STA $6FF2,X
			DEY
			BNE Saturate
		IncrementDone:
			RTS
		""");

		// Both map loaders finish by loading object CHR with rendering off.
		// Use the unused fourth overworld object sprite table for the OW wrapper.
		PutInBank(0x1F, 0xE92B, Blob.FromHex("4CBFE4"));
		PutInBank(0x1F, 0xE4BF, Blob.FromHex("2040E94CFAFD"));
		PutInBank(0x1F, 0xE91D, Blob.FromHex("4CF7FD"));
		PutInBank(0x1F, 0xFDF7, Blob.FromHex("209EE9"));
		PutInBank(0x1F, 0xFDFA, CreateLongJumpTableEntry(bank, 0xA2A0));
		Install(0xA2A0, 0xA300, """
			LDA mapflags
			AND #1
			BNE StandardTiles
			; Overworld object CHR occupies $1100-$16FF.
			LDA #$70
			STA $6FFD
			BNE UploadTiles
		StandardTiles:
			LDX cur_map
			LDA $A400,X
			STA $6FFB
			CLC
			ADC #$10
			STA $6FFD
			LDA $A440,X
			STA $6FFC
		UploadTiles:
			LDA #10
			STA $6FF5
			LDA $2002
			LDA $6FFD
			BEQ UploadDone
			LSR A
			LSR A
			LSR A
			LSR A
			ORA #$10
			STA $2006
			LDA #0
			STA $2006
			TAX
		UploadDigit:
			LDA $A500,X
			STA $2007
			INX
			CPX #176
			BNE UploadDigit
		UploadDone:
			RTS
		""");
		WriteCounterTiles();

		// Both normal and facing-player draws compute the NPC tile base as X+$10.
		// Redirect only the displaced object to its identical copy. $FE20 is
		// unused after the MMC3 swap routine, immediately before OnReset.
		PutInBank(0x1F, 0xFE20, Assembler.Assemble(new BA(0x1F, 0xFE20), "CounterObjectTile", """
			CPX $6FFB
			BNE OriginalTile
			LDA $6FFC
			RTS
		OriginalTile:
			TXA
			CLC
			ADC #$10
			RTS
		"""));
		foreach (var address in new[] { 0xE769, 0xE77A })
			PutInBank(0x1F, address, Blob.FromHex("2020FEEA"));

		// Hook only the map loops. InTalkReenterMap also calls DrawSMSprites
		// ($E40F), but returns to bank $11 via SwapPRG_skip. A long jump there
		// would restore the stale bank in $60FC and strand the dialogue.
		// GameScreenTracking moved $CF55-$CF6F and its stub ends at $CF5F.
		PutInBank(0x1F, 0xCF60, CreateLongJumpTableEntry(bank, 0xA300));
		PutInBank(0x1F, 0xC109, Blob.FromHex("2060CF")); // overworld ClearOAM
		PutInBank(0x1F, 0xC8F8, Blob.FromHex("2060CF")); // standard map DrawSMSprites
		Install(0xA300, 0xA400, """
			LDA mapflags
			AND #1
			BNE StandardSprites
			JSR ClearOAM
			LDY #0
			JMP FindDigits
		StandardSprites:
			JSR DrawSMSprites
			LDA $6FFD
			BEQ DrawDone
			LDY sprindex
			BEQ DrawDone
			CPY #$E1
			BCS DrawDone
		FindDigits:
			JSR SelectCounterPalette
			; Find both first significant digits, always drawing the units.
			LDX #4
		SkipStepZeros:
			LDA $6FF2,X
			BNE StepStart
			INX
			CPX #7
			BNE SkipStepZeros
		StepStart:
			STX $11
			LDX #0
		SkipCountZeros:
			LDA $6FF2,X
			BNE CenterDigits
			INX
			CPX #2
			BNE SkipCountZeros
		CenterDigits:
			; Center six-pixel glyphs on the mapman's midpoint ($78).
			TXA
			CLC
			ADC $11
			STA tmp
			ASL A
			ADC tmp
			ADC #$54
			STA tmp
		DrawDigit:
			LDA #$7E
			STA $0200,Y
			LDA $6FF2,X
			CLC
			ADC $6FFD
			STA $0201,Y
			LDA $12
			STA $0202,Y
			LDA tmp
			STA $0203,Y
			CLC
			ADC #6
			STA tmp
			INY
			INY
			INY
			INY
			INX
			CPX #4
			BNE NextDigit
			LDX $11
		NextDigit:
			CPX #8
			BNE DrawDigit
			STY sprindex
		DrawDone:
			RTS

		; Compare opaque slots 3 (digits) and 1 (backing) in each sprite
		; palette. Keep the first strong pair, or the largest luma difference.
		SelectCounterPalette:
			TYA
			PHA
			LDX #0
			STX tmp
			STX $11
		CheckPalette:
			LDY $03D3,X
			LDA $A480,Y
			LDY $03D1,X
			SEC
			SBC $A480,Y
			BCC NextPalette
			CMP $11
			BCC NextPalette
			BEQ NextPalette
			STX tmp
			STA $11
			CMP #160
			BCS PaletteDone
		NextPalette:
			TXA
			CLC
			ADC #4
			TAX
			CPX #16
			BNE CheckPalette
		PaletteDone:
			LDA tmp
			LSR A
			LSR A
			STA $12
			PLA
			TAY
			RTS
		""");
	}

	private void WriteCounterTiles()
	{
		// Each NPC gets a row of 16 sprite tiles, even on maps with duplicates.
		// Use an empty or redundant row without changing NPC IDs or object order.
		for (int map = 0; map <= (int)MapIndex.TitansTunnel; map++)
		{
			var slots = new Dictionary<byte, byte>();
			byte displaced = 0xF0, replacement = 0;
			for (byte slot = 0; slot < 15; slot++)
			{
				var id = Data[MapSpriteOffset + (map * MapSpriteCount + slot) * MapSpriteSize];
				if (id == 0 || !slots.TryAdd(Data[MapObjGfxOffset + id], (byte)((slot + 1) * 16)))
				{
					displaced = (byte)(slot * 16);
					if (id != 0)
						replacement = slots[Data[MapObjGfxOffset + id]];
					break;
				}
			}
			// If a custom map needs all 15 distinct rows, leave its graphics intact.
			PutInBank(0x0F, 0xA400 + map, displaced);
			PutInBank(0x0F, 0xA440 + map, replacement);
		}

		// Luma for each NES color, indexed by the live sprite palettes.
		PutInBank(0x0F, 0xA480, NESpalette.Select(CounterLuma).ToArray());

		// Five rows of four pixels, with color 3 on a color 1 backing.
		string[] glyphs = { "69996", "26227", "E168F", "E161E", "99F11", "F8E1E",
			"68E96", "F1244", "69696", "69716", "06060" };
		for (int i = 0; i < glyphs.Length; i++)
		{
			byte[] tile = new byte[16];
			Array.Fill(tile, (byte)0xFC, 0, 7);
			for (int row = 0; row < 5; row++)
				tile[9 + row] = (byte)(Convert.ToByte(glyphs[i][row].ToString(), 16) << 3);
			PutInBank(0x0F, 0xA500 + 16 * i, tile);
		}
	}
}
