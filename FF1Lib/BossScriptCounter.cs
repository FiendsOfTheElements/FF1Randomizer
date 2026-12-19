using FF1Lib.Assembly;
using RomUtilities;

namespace FF1Lib;

public partial class FF1Rom
{
	private void InstallBossScriptCounter(bool modernBattlefield)
	{
		// GameScreenTracking moved $C6FD-$C71D out of the fixed bank. Use the
		// space after its jump to cover both entries to the first round.
		PutInBank(0x0C, 0x9420, Blob.FromHex("2008C7")); // wrap RebuildEnemyRoster
		PutInBank(0x0C, 0x941D, Blob.FromHex("4C0EC7")); // surprised, skip commands
		PutInBank(0x1F, 0xC708, Assembler.Assemble(new BA(0x1F, 0xC708), "BossCounterHooks", """
			JSR UpdateBossCounter
			JMP RebuildEnemyRoster
			JSR UpdateBossCounter
			JMP BattleLogicLoop_DoCombat
		UpdateBossCounter:
			LDA #$1B
			JSR SwapPRG_L
			JMP $9B00
		"""));

		// One label per formation. A group uses the backdrop above the top
		// row, so it never overwrites a neighboring enemy. Save the original
		// seven backdrop tiles to restore if only non-boss enemies remain.
		var backdrop = GetFromBank(0x1F, 0xF3B1, 14);
		PutInBank(0x1B, 0x9D00, Enumerable.Range(0, EnemyCount)
			.Select(id => (byte)(Bosses.Contains(id) ? 1 : 0)).ToArray());
		PutInBank(0x1B, 0x9D80, Enumerable.Range(0, 9).Select(slot => (byte)(slot * 0x14)).ToArray());
		PutInBank(0x1B, 0x9D90, Enumerable.Range(0, 7)
			.Select(i => modernBattlefield ? (byte)0 : (byte)(backdrop[4 + i] + 12)).ToArray());

		var code = Assembler.Assemble(new BA(0x1B, 0x9B00), "BossScriptCounter", """
			LDX #0
		FindBoss:
			LDY btl_enemyIDs,X
			BMI NextSlot
			LDA $9D00,Y
			BNE FoundBoss
		NextSlot:
			INX
			CPX #9
			BNE FindBoss

			; PrepareEnemyFormation clears the three spare bytes below.
			; A nonzero count means a boss was alive last round.
			LDA $6BB4
			ORA $6BB5
			ORA $6C8D
			BNE ClearLabel
		ResumeBattle:
			LDA #$0C
			JMP SwapPRG_L

		ClearLabel:
			LDA #0
			STA $6BB4
			STA $6BB5
			STA $6C8D
			JSR BattleWaitForVBlank
			LDA $2002
			LDA #$20
			STA $2006
			LDA #$A6
			STA $2006
			LDX #0
		RestoreTile:
			LDA $9D90,X
			STA $2007
			INX
			CPX #7
			BNE RestoreTile
			JMP FinishFrame

		FoundBoss:
			; Increment once before command selection, including ambushes.
			; Saturate the three decimal digits at 999.
			INC $6BB4
			LDA $6BB4
			CMP #10
			BCC DrawCounter
			INC $6BB5
			LDA $6BB5
			CMP #10
			BCC ClearUnits
			INC $6C8D
			LDA $6C8D
			CMP #10
			BCC ClearTens
			LDA #9
			STA $6C8D
			STA $6BB5
			STA $6BB4
			BNE DrawCounter
		ClearTens:
			LDA #0
			STA $6BB5
		ClearUnits:
			LDA #0
			STA $6BB4

		DrawCounter:
			TXA
			PHA
			JSR BattleWaitForVBlank
			LDA $2002
			; The battle font lacks a colon. Replace the double period
			; in CHR RAM only, leaving the menu and dialogue fonts intact.
			LDA #$0C
			STA $2006
			LDA #$30
			STA $2006
			LDX #0
		ColonTile:
			LDA $9DA0,X
			STA $2007
			INX
			CPX #16
			BNE ColonTile

			; A solo boss in a mixed formation uses slot 0 ($20C2) if
			; large or slot 2 ($2148) if small, as with Garland.
			LDX #$20
			LDY #$A6
			LDA btl_enemycount
			CMP #1
			BNE SetPosition
			LDA btl_battletype
			CMP #4
			BEQ SetPosition
			CMP #2
			BNE NotMixed
			LDA btl_enemyIDs
			BPL RegularBoss
			INX
			LDY #$26
			BNE SetPosition
		NotMixed:
			CMP #3
			BNE RegularBoss
			LDY #$E5
			BNE SetPosition
		RegularBoss:
			LDY #$A2
			LDA btl_battletype
			BNE SetPosition
			INX
			LDY #$22
		SetPosition:
			STX $2006
			STY $2006
			; Center the five-tile opening label within the seven-tile
			; field. Expand right at 10 and left at 100.
			LDA $6C8D
			BNE Hundreds
			LDA #$FF
		Hundreds:
			ORA #$80
			STA $2007
			LDA $6BB5
			BNE Tens
			LDX $6C8D
			BEQ Units
		Tens:
			ORA #$80
			STA $2007
		Units:
			LDA $6BB4
			ORA #$80
			STA $2007

			; Use the same slot masks as Enemy_DoAi, without advancing AI.
			PLA
			TAX
			LDY $9D80,X
			LDA #$C3
			STA $2007
			LDA btl_enemystats+en_aimagpos,Y
			AND #7
			ORA #$80
			STA $2007
			LDA #$C3
			STA $2007
			LDA btl_enemystats+en_aiatkpos,Y
			AND #3
			ORA #$80
			STA $2007
			LDA $6BB5
			ORA $6C8D
			BNE FinishFrame
			LDA #$FF
			STA $2007
		FinishFrame:
			; Reset scroll and let CallMusicPlay restore the battle bank.
			LDA #$0C
			STA cur_bank
			JMP Battle_UpdatePPU_UpdateAudio_FixedBank
		""");
		if (code.Length > 0x200)
			throw new InvalidOperationException("Boss script counter overlaps its tables.");
		PutInBank(0x1B, 0x9B00, code);
		PutInBank(0x1B, 0x9DA0, Blob.FromHex("0000181800181800FFFFFFFFFFFFFFFF"));
	}
}
