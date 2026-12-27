using FF1Lib.Assembly;

namespace FF1Lib
{
	public partial class FF1Rom
	{
		/* Bank 0C / 1F addresses read or patched by EnableDragoon, in addition to the
		 * command-box and cursor addresses EnableThrow names in Throw.cs. */
		const int CommandBoxDrinkY = 0xFA2C;
		const int BattleSpriteHomeX = 0x9741;
		const int BattleSpriteHomeY = 0x974F;
		const int BattleSpriteHomeYStride = 5;
		const int TargetOnePlayerValid = 0x9659;
		const byte JsrOpcode = 0x20;

		/* JUMP is a Fight command ($04) with bit 6 of the effect byte set.
		 * Takeoff sets status 1 and ends that turn. The next menu pass
		 * promotes status to 2 and skips input. Only then does execution
		 * land.
		 * Disassembly for the raw-hex bank 04/0C/1B/1F hooks below is in
		 * FF1Lib/asm/0C_Dragoon.asm. The bank 04 routines (JumpMainSource) and
		 * the RAM stubs (JumpMenuSource, JumpDrawStubSource,
		 * JumpValidStubSource) live in this file. */
		public void EnableDragoon(Flags flags)
		{
			if (!flags.Dragoon || !AnyClassHasBlursing(BonusMalusAction.Dragoon))
			{
				return;
			}

			bool throwOn = flags.Throw == ThrowMode.NinjaOnly ||
				(flags.Throw == ThrowMode.Blursing && AnyClassHasBlursing(BonusMalusAction.Throw));

			/* These three routines are assembled for RAM, not for their place in ROM.
			 * Each is stored in bank 04 and copied into RAM by bank 04 code (the menu
			 * by Jump_CopyMenu, the others by Jump_Enter at battle start), then run
			 * from RAM while bank 0C is mapped, because bank 04 is swapped out by then. */
			byte[] menu = Assembler.Assemble(new BA(0x0C, 0x6E50), "JumpMenu", JumpMenuSource);
			/* RAM $6E65: three PHA cross-bank jumps into bank 04 for enemy target
			 * selection ($6E65), enemy area spells ($6E71), and spell resolution ($6E7D).
			 * PhaTrampoline() is defined in FF1Lib/Throw.cs. */
			byte[] tgtStub = PhaTrampoline(0x8B5B, true)
				.Concat(PhaTrampoline(0x8B5E, true))
				.Concat(PhaTrampoline(0x8B61, false))
				.ToArray();
			byte[] valStub = Assembler.Assemble(new BA(0x0C, 0x6EC0), "JumpVal", JumpValidStubSource);
			byte[] drawStub = Assembler.Assemble(new BA(0x0C, 0x6E8E), "JumpDraw", JumpDrawStubSource);
			if (menu.Length == 0 || menu.Length >= 128)
			{
				throw new Exception($"Jump menu dispatcher is {menu.Length} bytes.");
			}
			/* RAM copies run back to back: target $6E65, draw $6E8E, bank-switch tail
			 * $6EB6, valid $6EC0, sprite far-call $6ED5. */
			if (tgtStub.Length == 0 || tgtStub.Length > 0x29)
			{
				throw new Exception($"Jump target stub is {tgtStub.Length} bytes.");
			}
			if (valStub.Length == 0 || valStub.Length > 0x15)
			{
				throw new Exception($"Jump valid stub is {valStub.Length} bytes.");
			}
			if (drawStub.Length == 0 || drawStub.Length > 0x28)
			{
				throw new Exception($"Jump draw stub is {drawStub.Length} bytes.");
			}

			string mainSource = JumpMainSource
				.Replace("MENU_LEN", menu.Length.ToString())
				.Replace("TGT_LEN", tgtStub.Length.ToString())
				.Replace("VAL_LEN", valStub.Length.ToString())
				.Replace("DRAW_LEN", drawStub.Length.ToString())
				.Replace("SPRITE_LEN", "24")
				.Replace("TURN_LEN", "12");
			byte[] main = Assembler.Assemble(new BA(0x04, 0x8B40), "Jump", mainSource);
			if (main.Length > 0x8C0)
			{
				throw new Exception($"Jump code is {main.Length} bytes and overlaps its data.");
			}

			/* Combat routines at $8B40. The menu dispatcher is shared with THROW at $8900. */
			PutInBank(0x04, 0x8B40, main);
			if (!throwOn)
			{
				PutInBank(0x04, 0x8900, menu);
			}

			/* Which classes can JUMP. */
			for (int i = 0; i < 12; i++)
			{
				ClassData cls = ClassData[(Classes)i];
				byte canJump = (byte)(cls.ToggleBlursings.Contains(BonusMalusAction.Dragoon) ? 1 : 0);
				PutInBank(0x04, 0x9400 + i, canJump);
			}

			/* JUMP is one tile longer than RUN and fits without shifting.
			 * If THROW already moved the right column, keep that X. */
			byte runX = GetByteFromBank(0x1F, CommandBoxRunX);
			byte jumpY = GetByteFromBank(0x1F, throwOn ? CommandBoxDrinkY : CommandBoxMagicY);
			for (int i = 0; i < 16; i++)
			{
				byte curs = GetByteFromBank(0x0C, BattleCursorPositions + i);
				if (throwOn && (i & 1) == 0 && i >= 8)
				{
					curs = (byte)(curs - 8);
				}
				PutInBank(0x04, 0x940C + i, curs);
			}

			/* Right-column cursor Y: MAGIC's row when JUMP replaces MAGIC, and DRINK's
			 * row as well when THROW is on so JUMP sits at DRINK. */
			if (throwOn)
			{
				PutInBank(0x04, 0x940C + 11, GetByteFromBank(0x0C, BattleCursorPositions + 3));
				PutInBank(0x04, 0x940C + 13, GetByteFromBank(0x0C, BattleCursorPositions + 5));
			}
			else
			{
				PutInBank(0x04, 0x940C + 11, GetByteFromBank(0x0C, BattleCursorPositions + 3));
			}

			/* Label X/Y, whether THROW shares the menu, and autoretarget. */
			PutInBank(0x04, 0x941C, runX);
			PutInBank(0x04, 0x941D, jumpY);
			PutInBank(0x04, 0x941E, (byte)(throwOn ? 1 : 0));
			PutInBank(0x04, 0x941F, (byte)(flags.AutoRetargeting ? 1 : 0));

			/* RAM-stub images copied by Jump_Enter: enemy-target skip, player-target
			 * validity, waiting-slot X/Y for the walk home, hide-sprite, sprite far-call,
			 * and the turn-gate trampoline. The waiting slot comes from the immediates
			 * EnterBattlePrepareSprites uses to place each character. */
			PutInBank(0x04, 0x9420, tgtStub);
			PutInBank(0x04, 0x9450, valStub);
			PutInBank(0x04, 0x9465, GetByteFromBank(0x0C, BattleSpriteHomeX));
			for (int i = 0; i < 4; i++)
			{
				PutInBank(0x04, 0x9466 + i, GetByteFromBank(0x0C, BattleSpriteHomeY + (i * BattleSpriteHomeYStride)));
			}
			PutInBank(0x04, 0x9470, drawStub);
			/* Sprite far-call, copied to RAM $6ED5: bank 04 calls UpdateSprites_TwoFrames
			 * in bank 0C and gets control back in bank 04 with A/X/Y preserved. */
			PutInBank(0x04, 0x94A0, Blob.FromHex("488A489848A90C2003FE20CB9EA9042003FE68A868AA6860"));
			/* Turn-gate trampoline, copied to RAM $6EF0: PHA cross-bank jump into
			 * Jump_DoTurnGate in bank 04. It has to run from RAM because $A1BF only has
			 * room for a JSR. PhaTrampoline() is defined in FF1Lib/Throw.cs. */
			PutInBank(0x04, 0x94B8, PhaTrampoline(0x8B58, true));

			/* DrawCharacter ($9910) calls the hide-sprite stub so airborne characters are not drawn. */
			byte[] bank0C = GetFromBank(0x0C, 0x8000, 0x4000).ToBytes();
			for (int i = 0; i < bank0C.Length - 2; i++)
			{
				if (bank0C[i] == JsrOpcode && bank0C[i + 1] == 0x10 && bank0C[i + 2] == 0x99)
				{
					PutInBank(0x0C, 0x8000 + i, Blob.FromHex("208E6E"));
				}
			}

			/* Weapon stats if THROW did not already copy them. */
			if (!throwOn)
			{
				PutInBank(0x04, 0x8A00, Get(WeaponOffset, WeaponCount * WeaponSize));
			}

			/* Command-cursor path and DrawCommandBox flush through Jump_AddCommand.
			 * $9A2C and ThrowFlushHook ($94C3) are PHA cross-bank jumps into bank 04.
			 * Bank 04 returns to $9A37 through the Jump_Return RAM tail. The flush hook
			 * is shared with THROW and sits in the old command dispatch space before
			 * lut_BattleSubMenu at $94DE, preserving magic's Cursor_Left at $9CF0.
			 * The fixed-bank jump is only written when THROW did not already claim it. */
			PutInBank(0x0C, 0x9A2C, PhaTrampoline(0x8B40, false));
			PutInBank(0x0C, 0x9A37, Blob.FromHex("4C0E9D"));
			PutInBank(0x0C, ThrowFlushHook, PhaTrampoline(0x8B4F, false));
			if (!throwOn)
			{
				int commandFlush = GetByteFromBank(0x1F, CommandFlushWait) == 0x4C ? CommandFlushWait : CommandFlushVanilla;
				PutInBank(0x1F, commandFlush, new byte[] { 0x4C, (byte)(ThrowFlushHook & 0xFF), (byte)(ThrowFlushHook >> 8) });
			}

			/* A on the command menu, physical-attack entry, walk-forward swing,
			 * DoBattleRound turn gate, command-menu input, and battle-start sprite prep.
			 * Each PhaTrampoline is a PHA cross-bank jump into bank 04. The turn gate at
			 * $A1BF is a JSR to the RAM trampoline at $6EF0, which does the same jump. */
			PutInBank(0x0C, 0x94B8, PhaTrampoline(0x8B43, false));
			PutInBank(0x0C, 0xA4BA, PhaTrampoline(0x8B46, true));
			PutInBank(0x0C, 0x9E70, PhaTrampoline(0x8B49, true));
			PutInBank(0x0C, 0xA1BF, Blob.FromHex("20F06E"));
			PutInBank(0x0C, 0x9477, PhaTrampoline(0x8B52, true));
			PutInBank(0x0C, 0x9724, PhaTrampoline(0x8B55, false));

			/* Enemy targeting skips airborne players and ends the action if no valid
			 * target remains. Enemy area spells skip airborne players before flashing
			 * them, and the common spell entry prevents any spell from affecting an
			 * airborne player. These RAM trampolines switch to bank 04.
			 * Player magic targeting treats a jumper as invalid, including TargetOnePlayer
			 * when it is still vanilla; that RAM stub keeps bank 0C mapped. */
			PutInBank(0x0C, 0xB356, Blob.FromHex("4C656E"));
			PutInBank(0x0C, 0xB5C5, new byte[] { 0x4C, 0x71, 0x6E, 0xEA });
			PutInBank(0x0C, 0xB5B0, new byte[] { 0x4C, 0x7D, 0x6E });
			PutInBank(0x0C, 0xB430, Blob.FromHex("4CC06E"));
			if (GetByteFromBank(0x0C, TargetOnePlayerValid) == 0xA0 && GetByteFromBank(0x0C, TargetOnePlayerValid + 1) == 0x01)
			{
				PutInBank(0x0C, TargetOnePlayerValid, Blob.FromHex("4CC06E"));
			}

			/* Throw miss gate and damage inject when THROW is not installed. */
			if (!throwOn)
			{
				PutInBank(0x0C, 0xA7EE, Blob.FromHex("202EADEA"));
				PutInBank(0x0C, 0xA857, Blob.FromHex("203DAD"));
				PutInBank(0x0C, 0xAD2C, Blob.FromHex("1029C9C8D006ADC36DD0016068684CF5A7ADC36DC901D00FADDE6D8D6068ADDF6D8D6168CEC36D8A4C7BAE"));
				PutInBank(0x1B, 0x9465, Blob.FromHex("4C7094"));
				PutInBank(0x1B, 0x9470, Blob.FromHex("A9008DC36D8DDE6D8DDF6DA9AD48A92B48A90C4C03FE"));
			}
		}

		const string JumpDrawStubSource = """
			PHA
			TAX
			LDA $6DE0, X
			BNE Jump_DrawSkip
			PLA
			JMP DrawCharacter
			Jump_DrawSkip:
				PLA
				ASL
				ASL
				ASL
				STA $88
				ASL
				CLC
				ADC $88
				CLC
				ADC #16
				TAX
				LDA #$F0
				LDY #6
			Jump_DrawWipe:
				STA oam, X
				INX
				INX
				INX
				INX
				DEY
				BNE Jump_DrawWipe
				RTS
			""";

		const string JumpValidStubSource = """
			LDY #$01
			LDA ($92), Y
			AND #$03
			BNE Jump_ValidDone
			LDA $92
			LSR
			LSR
			LSR
			LSR
			LSR
			LSR
			TAX
			LDA $6DE0, X
			Jump_ValidDone:
				RTS
			""";

		const string JumpMenuSource = """
			LDA btlcurs_y
			AND #$03
			ASL
			TAY
			LDA lut_BattleSubMenu, Y
			STA $88
			LDA lut_BattleSubMenu+1, Y
			STA $89
			JMP ($0088)
			""";

		const string JumpMainSource = """
			JMP Jump_DrawLabel
			JMP Jump_MenuA
			JMP Jump_AttackEntry
			JMP Jump_WalkGate
			JMP Jump_AddCommand
			JMP Jump_AddCommand
			JMP Jump_InputGate
			JMP Jump_Enter
			JMP Jump_DoTurnGate
			JMP Jump_EnemyTarget
			JMP Jump_EnemyAreaSpell
			JMP Jump_SpellGate

			; Entered through the RAM trampoline at $6E65. A is the candidate's
			; dead/stone flag. Preserve GetRandomPlayerTarget's saved A and X.
			Jump_EnemyTarget:
				PLA
				BNE Jump_EnemyTargetBad
				LDX btl_randomplayer
				LDA $6DE0, X
				BNE Jump_EnemyTargetBad
			Jump_EnemyTargetDone:
				LDA #$00
				STA $6DEE
				PLA
				TAX
				PLA
				STA $6DC1
				JMP Jump_Return
			Jump_EnemyTargetBad:
				INC $6DEE
				LDA $6DEE
				CMP #$20
				BCC Jump_EnemyTargetRetry

				; Random attempts are exhausted. Find any living player on the ground.
				LDX #$00
				LDA btl_drawflagsA
				ORA btl_drawflagsB
				STA $6DED
			Jump_EnemyTargetScan:
				LSR $6DED
				BCS Jump_EnemyTargetNext
				LDA $6DE0, X
				BEQ Jump_EnemyTargetFound
			Jump_EnemyTargetNext:
				INX
				CPX #$04
				BCC Jump_EnemyTargetScan

				; No valid target. The only callers are ChooseAndAttackPlayer and
				; Battle_CastMagicOnRandomPlayer. Discard GetRandomPlayerTarget's saved
				; registers and its return address to end that action without a target.
				; DoBattleRound has already cleared the defender ailments for this turn.
				LDA #$00
				STA $6DEE
				STA $6DC1
				PLA
				PLA
				PLA
				PLA
				JMP Jump_Return
			Jump_EnemyTargetFound:
				STX btl_randomplayer
				JMP Jump_EnemyTargetDone
			Jump_EnemyTargetRetry:
				LDA #$B3
				PHA
				LDA #$27
				PHA
				LDA #$00
				STA $6DC1
				JMP Jump_Return

			; Entered through the RAM trampoline at $6E71. A is the player's
			; dead/stone flag. Skip airborne players before the area spell flashes them.
			Jump_EnemyAreaSpell:
				PLA
				BNE Jump_EnemyAreaSkip
				LDX $6BCE
				LDA $6DE0, X
				BNE Jump_EnemyAreaSkip
				LDA #$B5
				PHA
				LDA #$C8
				PHA
				JMP Jump_DefenseReturn
			Jump_EnemyAreaSkip:
				LDA #$B5
				PHA
				LDA #$DF
				PHA
			Jump_DefenseReturn:
				LDA #$00
				STA $6DC1
				JMP Jump_Return

			; Entered through the RAM trampoline at $6E7D when a spell resolves.
			; A player who has landed by this point receives the spell normally.
			Jump_SpellGate:
				LDA btl_defender
				AND #$03
				TAX
				LDA $6DE0, X
				BNE Jump_DefenseReturn
				; Return to bank 0C and perform the spell, then save the defender stats.
				LDA #$B7
				PHA
				LDA #$8F
				PHA
				LDA #$B7
				PHA
				LDA #$CC
				PHA
				JMP Jump_DefenseReturn

			Jump_AddCommand:
				LDY #$00
			Jump_AddCopy:
				LDA Jump_StrJump, Y
				STA $6DE8, Y
				INY
				CPY #$05
				BNE Jump_AddCopy
				LDA #$E8
				STA btl_msgdraw_srcptr
				LDA #$6D
				STA btl_msgdraw_srcptr+1
				LDA #$01
				STA btl_msgdraw_hdr
				LDA $941C
				STA btl_msgdraw_x
				LDA $941D
				STA btl_msgdraw_y
				JSR BattleDraw_AddBlockToBuffer
				LDA $941E
				BEQ Jump_AddFlush
				JMP $800F
			; Swap back to bank 0C and RTS into the command-box flush at $F648.
			Jump_AddFlush:
				LDA #$F6
				PHA
				LDA #$47
				PHA
				LDA #$0C
				JMP SwapPRG_L

			Jump_DrawLabel:
				LDY #$00
			Jump_CopyCurs:
				LDA $940C, Y
				STA btlcurs_positions, Y
				INY
				CPY #16
				BNE Jump_CopyCurs
				LDA #$9A
				PHA
				LDA #$36
				PHA
				JMP Jump_Return

			Jump_MenuA:
				LDA btlcurs_x
				AND #$01
				BEQ Jump_MenuNotJump
				LDA $941E
				BEQ Jump_MenuRow1
				LDA btlcurs_y
				AND #$03
				CMP #$02
				BEQ Jump_MenuJump
				JMP $8003
			Jump_MenuRow1:
				LDA btlcurs_y
				AND #$03
				CMP #$01
				BEQ Jump_MenuJump
			Jump_MenuNotJump:
				LDA $941E
				BEQ Jump_MenuAlone
				JMP $8003
			Jump_MenuAlone:
				LDA btlcurs_x
				AND #$01
				BEQ Jump_MenuLeft
			Jump_MenuRun:
				LDA btlcmd_curchar
				ORA #$80
				TAY
				LDA #$20
				STA $6DC1
				LDA #$93
				PHA
				LDA #$5C
				PHA
				JMP Jump_Return
			Jump_MenuLeft:
				JSR Jump_CopyMenu
				LDA #$6E
				PHA
				LDA #$4F
				PHA
				LDA #$00
				STA $6DC1
				JMP Jump_Return
			Jump_MenuJump:
				JSR Jump_ClassHas
				BEQ Jump_MenuDeny
				JSR Jump_Select
				LDA $6DC4
				BEQ Jump_MenuCancel
				LDY btlcmd_curchar
				LDA btlcmd_target
				STA $6DE4, Y
				LDX #$40
				LDY btlcmd_target
				LDA #$04
				STA $6DC1
				LDA #$93
				PHA
				LDA #$5C
				PHA
				JMP Jump_Return
			Jump_MenuDeny:
				LDX #<Jump_StrCant
				LDY #>Jump_StrCant
				JSR Jump_Say
			Jump_MenuCancel:
				LDA #$94
				PHA
				LDA #$AE
				PHA
				JMP Jump_Return

			Jump_Select:
				LDA #$00
				STA $6DC4
				JSR Jump_CallEnemyMenu
				CMP #$02
				BEQ Jump_SelectBack
				LDA btl_battletype
				CMP #$03
				BCC Jump_SelectKeep
				LDA #$00
				STA btlcmd_target
			Jump_SelectKeep:
				LDA #$01
				STA $6DC4
			Jump_SelectBack:
				RTS

			Jump_Say:
				LDA #$04
				JSR DrawCombatBox_L
			Jump_SayWait:
				JSR Jump_CallInput
				BEQ Jump_SayWait
				LDA #$01
				JSR Jump_CallUndraw
				RTS

			Jump_InputGate:
				PLA
				AND #$03
				STA btlcmd_curchar
				TAX
				LDA #$00
				STA $6DEF
				LDA $6DE0, X
				BEQ Jump_InputNormal
				LDA #$02
				STA $6DE0, X
				TXA
				ASL
				ASL
				TAY
				LDA #$04
				STA $688F, Y
				LDA #$40
				STA $6890, Y
				LDA $6DE4, X
				STA $6891, Y
				LDA #$00
				STA $6DC1
				JMP Jump_Return
			Jump_InputNormal:
				TXA
				JSR Jump_CallPrep
				LDY #$01
				LDA (btl_ob_charstat_ptr), Y
				AND #$33
				BEQ Jump_InputMenu
				AND #$03
				PHA
				LDA btlcmd_curchar
				ASL
				ASL
				TAY
				PLA
				STA $688F, Y
				LDA #$00
				STA $6DC1
				JMP Jump_Return
			Jump_InputMenu:
				LDA #$94
				PHA
				LDA #$95
				PHA
				LDA #$00
				STA $6DC1
				JMP Jump_Return

			Jump_Enter:
				LDY #$00
			Jump_EnterCopy:
				LDA $9420, Y
				STA $6E65, Y
				INY
				CPY #TGT_LEN
				BNE Jump_EnterCopy
				LDY #$00
			Jump_EnterCopy2:
				LDA $9450, Y
				STA $6EC0, Y
				INY
				CPY #VAL_LEN
				BNE Jump_EnterCopy2
				LDY #$00
			Jump_EnterCopy3:
				LDA $9470, Y
				STA $6E8E, Y
				INY
				CPY #DRAW_LEN
				BNE Jump_EnterCopy3
				LDY #$00
			Jump_EnterCopy4:
				LDA $94A0, Y
				STA $6ED5, Y
				INY
				CPY #SPRITE_LEN
				BNE Jump_EnterCopy4
				LDY #$00
			Jump_EnterCopy5:
				LDA $94B8, Y
				STA $6EF0, Y
				INY
				CPY #TURN_LEN
				BNE Jump_EnterCopy5
				LDA #$00
				STA btl_drawflagsA
				STA btl_drawflagsB
				STA $6DE0
				STA $6DE1
				STA $6DE2
				STA $6DE3
				STA $6DE4
				STA $6DE5
				STA $6DE6
				STA $6DE7
				STA $6DEE
				STA $6DEF
				STA btl_msgdraw_blockcount
				STA $6AF8
				STA btlattackspr_nodraw
				JSR Jump_CallOAM
				JSR Jump_CallFrame
				JSR Jump_CallPPU
				LDA #$97
				PHA
				LDA #$3F
				PHA
				LDA #$00
				STA $6DC1
				JMP Jump_Return

			Jump_DoTurnGate:
				PLA
				BMI Jump_TurnPlayer
				STA $6DC1
				LDA #$A3
				PHA
				LDA #$51
				PHA
				JMP Jump_Return
			Jump_TurnPlayer:
				AND #$03
				TAX
				LDA $6DE0, X
				CMP #$01
				BEQ Jump_TurnSkip
				TXA
				ASL
				ASL
				TAY
				LDA $688F, Y
				CMP #$04
				BNE Jump_TurnNormal
				LDA $6890, Y
				AND #$40
				BEQ Jump_TurnNormal
				LDA $6DE0, X
				BNE Jump_TurnNormal
				STX battle_attacker_index
				JSR Jump_Takeoff
				LDA battle_attacker_index
				ASL
				ASL
				TAY
				LDA #$00
				STA $688F, Y
			Jump_TurnSkip:
				LDA #$00
				STA $6DC1
				JMP Jump_Return
			Jump_TurnNormal:
				TXA
				ORA #$80
				STA $6DC1
				LDA #$A3
				PHA
				LDA #$51
				PHA
				JMP Jump_Return

			Jump_AttackEntry:
				PLA
				AND #$03
				STA battle_attacker_index
				STX $6DC4
				ASL
				ASL
				TAY
				LDA $6890, Y
				AND #$40
				BNE Jump_AttackJump
				LDA $941E
				BEQ Jump_AttackVanilla
				LDA battle_attacker_index
				PHA
				LDX $6DC4
				JMP $8006
			Jump_AttackVanilla:
				LDX $6DC4
				JMP Jump_AttackResume
			Jump_AttackJump:
				LDA battle_attacker_index
				TAX
				LDA $6DE0, X
				BEQ Jump_AttackTake
				CMP #$02
				BEQ Jump_AttackLand
				LDA #$00
				STA $6DC1
				JMP Jump_Return
			Jump_AttackTake:
				JSR Jump_Takeoff
				LDA battle_attacker_index
				ASL
				ASL
				TAY
				LDA #$00
				STA $688F, Y
				STA $6DC1
				JMP Jump_Return
			Jump_AttackLand:
				LDA #$01
				STA $6DEF
				LDA battle_attacker_index
				JSR Jump_CallPrep
				JSR Jump_ApplyWeapon
				LDX $6DC4
			Jump_AttackResume:
				LDA $941F
				BEQ Jump_AttackDirect
				STX battle_defender_index
				STX btl_defender
				LDA #$92
				PHA
				LDA #$F3
				PHA
				LDA #$00
				STA $6DC1
				JMP Jump_Return
			Jump_AttackDirect:
				STX battle_defender_index
				STX btl_defender
				LDA #$A4
				PHA
				LDA #$C7
				PHA
				LDA #$00
				STA $6DC1
				JMP Jump_Return

			Jump_WalkGate:
				PLA
				STA btl_animatingchar
				STX btlattackspr_gfx
				STY btlattackspr_wepmag
				LDA $6DEF
				BNE Jump_WalkLand
				LDA $941E
				BEQ Jump_WalkNormal
				LDA btl_animatingchar
				PHA
				JMP $8009
			Jump_WalkNormal:
				LDA #$FE
				STA $68AB
				LDA #$9E
				PHA
				LDA #$7D
				PHA
				LDA #$00
				STA $6DC1
				JMP Jump_Return
			Jump_WalkLand:
				LDA #$00
				STA $6DEF
				LDX btl_animatingchar
				STA $6DE0, X
				JSR Jump_Land
				JSR Jump_WalkHome
				LDA btl_animatingchar
				PHA
				LDA #<SetNaturalPose
				STA $6DDE
				LDA #>SetNaturalPose
				STA $6DDF
				PLA
				JSR Jump_Far0C
				LDA math_numhits
				STA $6DC4
				JSR Jump_AutoCrit
				LDA #$00
				STA $6DC1
				JMP Jump_Return

			Jump_Takeoff:
				LDA btl_curturn
				PHA
				LDA battle_attacker_index
				STA btl_animatingchar
				ASL
				ASL
				TAX
				LDA #CHARPOSE_WALK
				STA btl_chardraw_pose, X
				LDA #8
				STA $6DCE
			Jump_TakeWalk:
				LDA btl_chardraw_x, X
				SEC
				SBC #$02
				STA btl_chardraw_x, X
				JSR Jump_CallSprites
				DEC $6DCE
				BNE Jump_TakeWalk
				LDA #CHARPOSE_CROUCH
				STA btl_chardraw_pose, X
				LDA #8
				STA $6DCE
			Jump_TakeCrouch:
				JSR Jump_CallSprites
				DEC $6DCE
				BNE Jump_TakeCrouch
				LDA #32
				STA $6DCE
			Jump_TakeLoop:
				LDA btl_chardraw_y, X
				CMP #$10
				BCC Jump_TakeHide
				SEC
				SBC #$08
				STA btl_chardraw_y, X
				LDA btl_chardraw_x, X
				SEC
				SBC #$03
				STA btl_chardraw_x, X
				JSR Jump_CallSprites
				DEC $6DCE
				BNE Jump_TakeLoop
			Jump_TakeHide:
				TXA
				PHA
				LDX btl_animatingchar
				LDA #$01
				STA $6DE0, X
				PLA
				TAX
				JSR Jump_CallSprites
				PLA
				STA btl_curturn
				RTS

			Jump_Land:
				JSR Jump_SetupDest
				LDA btl_animatingchar
				ASL
				ASL
				TAX
				LDA $6DCB
				STA btl_chardraw_x, X
				LDA #$00
				STA btl_chardraw_y, X
				LDA #CHARPOSE_CROUCH
				STA btl_chardraw_pose, X
				LDA #20
				STA $6DCE
			Jump_LandLoop:
				LDA btl_chardraw_y, X
				CMP $6DCC
				BCS Jump_LandSnap
				CLC
				ADC #$08
				STA btl_chardraw_y, X
				JSR Jump_CallSprites
				DEC $6DCE
				BNE Jump_LandLoop
			Jump_LandSnap:
				LDA $6DCC
				STA btl_chardraw_y, X
				JMP Jump_CallSprites

			Jump_WalkHome:
				LDA btl_animatingchar
				TAY
				ASL
				ASL
				TAX
				LDA $9465
				STA $6DCB
				LDA $9466, Y
				STA $6DCC
				LDA #CHARPOSE_WALK
				STA btl_chardraw_pose, X
				LDA #32
				STA $6DCE
			Jump_HomeLoop:
				LDA btl_chardraw_x, X
				CMP $6DCB
				BCS Jump_HomeXOk
				CLC
				ADC #$08
				STA btl_chardraw_x, X
			Jump_HomeXOk:
				LDA btl_chardraw_y, X
				CMP $6DCC
				BEQ Jump_HomeYOk
				BCC Jump_HomeYDown
				SEC
				SBC #$08
				STA btl_chardraw_y, X
				JMP Jump_HomeYOk
			Jump_HomeYDown:
				CLC
				ADC #$08
				STA btl_chardraw_y, X
			Jump_HomeYOk:
				JSR Jump_CallSprites
				LDA btl_chardraw_x, X
				CMP $6DCB
				BNE Jump_HomeMore
				LDA btl_chardraw_y, X
				CMP $6DCC
				BEQ Jump_HomeDone
			Jump_HomeMore:
				DEC $6DCE
				BNE Jump_HomeLoop
			Jump_HomeDone:
				LDA $6DCB
				STA btl_chardraw_x, X
				LDA $6DCC
				STA btl_chardraw_y, X
				LDA #CHARPOSE_STAND
				STA btl_chardraw_pose, X
				JMP Jump_CallSprites

			; math_basedamage is already strength + weapon, plus the type bonus
			; DoPhysicalAttack applied. Each hit is twice that, then absorb once.
			Jump_AutoCrit:
				LDA #$FF
				STA math_hitchance
				STA math_critchance
				LDA #$01
				STA $6DC3
				LDA $6DC4
				BNE Jump_SumCount
				LDA #$01
				STA $6DC4
			Jump_SumCount:
				LDA #$00
				STA $6DDE
				STA $6DDF
			Jump_SumLoop:
				LDX #$02
			Jump_SumTwice:
				CLC
				LDA $6DDE
				ADC math_basedamage
				STA $6DDE
				LDA $6DDF
				ADC math_basedamage+1
				STA $6DDF
				BCC Jump_SumOnce
				LDA #$FF
				STA $6DDE
				STA $6DDF
			Jump_SumOnce:
				DEX
				BNE Jump_SumTwice
				DEC $6DC4
				BNE Jump_SumLoop
				LDA $6DDE
				SEC
				SBC btl_defender_absorb
				STA $6DDE
				LDA $6DDF
				SBC #$00
				STA $6DDF
				BCS Jump_SumFloor
				LDA #$00
				STA $6DDE
				STA $6DDF
			Jump_SumFloor:
				LDA $6DDE
				ORA $6DDF
				BNE Jump_SumHits
				INC $6DDE
			Jump_SumHits:
				LDA #$01
				STA math_numhits
				RTS

			Jump_ApplyWeapon:
				LDA #$00
				STA $6DC6
				LDY #$18
				JSR Jump_Consider
				LDY #$19
				JSR Jump_Consider
				LDY #$1A
				JSR Jump_Consider
				LDY #$1B
				JSR Jump_Consider
				LDA $6DD8
				LDY #$0E
				STA (btl_ib_charstat_ptr), Y
				LDA $6DD9
				LDY #$0D
				STA (btl_ib_charstat_ptr), Y
				RTS

			Jump_Consider:
				LDA (btl_ob_charstat_ptr), Y
				BPL Jump_ConsiderNo
				AND #$7F
				BEQ Jump_ConsiderNo
				SEC
				SBC #$01
				CMP #40
				BCS Jump_ConsiderNo
				JSR Jump_Lookup
				LDA $6DD5
				STA $6DC6
			Jump_ConsiderNo:
				RTS

			Jump_Lookup:
				STA $6DCE
				LDA #$00
				STA $89
				LDA $6DCE
				ASL
				ROL $89
				ASL
				ROL $89
				ASL
				ROL $89
				STA $88
				LDA $89
				CLC
				ADC #$8A
				STA $89
				LDY #$00
			Jump_LookupCopy:
				LDA ($88), Y
				STA $6DD4, Y
				INY
				CPY #$08
				BNE Jump_LookupCopy
				RTS

			Jump_SetupDest:
				LDA btl_battletype
				CMP #$03
				BCS Jump_DestFiend
				LDA battle_defender_index
				CMP #$09
				BCC Jump_DestIndex
				LDA #$00
			Jump_DestIndex:
				STA $6DCE
				LDA btl_battletype
				BEQ Jump_Dest9
				CMP #$01
				BEQ Jump_Dest4
				LDA $6DCE
				CMP #$02
				BCC Jump_Dest4
				SEC
				SBC #$02
				CMP #$06
				BCC Jump_Dest6Ok
				LDA #$00
			Jump_Dest6Ok:
				ASL
				TAY
				LDA Jump_Coords6, Y
				STA $6DCB
				INY
				LDA Jump_Coords6, Y
				STA $6DCC
				RTS
			Jump_Dest9:
				LDA $6DCE
				ASL
				TAY
				LDA Jump_Coords9, Y
				STA $6DCB
				INY
				LDA Jump_Coords9, Y
				STA $6DCC
				RTS
			Jump_Dest4:
				LDA $6DCE
				CMP #$04
				BCC Jump_Dest4Ok
				LDA #$00
			Jump_Dest4Ok:
				ASL
				TAY
				LDA Jump_Coords4, Y
				STA $6DCB
				INY
				LDA Jump_Coords4, Y
				STA $6DCC
				RTS
			Jump_DestFiend:
				LDA #$20
				STA $6DCB
				LDA #$40
				STA $6DCC
				RTS

			Jump_ClassHas:
				LDY #$00
				LDA (btl_ob_charstat_ptr), Y
				CMP #12
				BCS Jump_ClassNo
				TAX
				LDA $9400, X
				RTS
			Jump_ClassNo:
				LDA #$00
				RTS

			Jump_CopyMenu:
				LDY #$00
			Jump_CopyMenuLoop:
				LDA $8900, Y
				STA $6E50, Y
				INY
				CPY #MENU_LEN
				BNE Jump_CopyMenuLoop
				RTS

			; UndrawNBattleBlocks_L swaps back to battle_bank before returning, so this
			; stub runs from RAM at $6E50 and swaps back to bank 04 itself.
			Jump_CallUndraw:
				PHA
				LDX #$00
			Jump_CopyUndraw:
				LDA Jump_StubUndraw, X
				STA $6E50, X
				INX
				CPX #8
				BNE Jump_CopyUndraw
				PLA
				JMP $6E50
			Jump_StubUndraw:
				JSR UndrawNBattleBlocks_L
				LDA #$04
				JMP SwapPRG_L
			Jump_CallEnemyMenu:
				LDA #<SelectEnemyTarget
				STA $6DDE
				LDA #>SelectEnemyTarget
				STA $6DDF
				JMP Jump_Far0C
			Jump_CallInput:
				LDA #<DoFrame_WithInput
				STA $6DDE
				LDA #>DoFrame_WithInput
				STA $6DDF
				JMP Jump_Far0C
			Jump_CallPrep:
				PHA
				LDA #<PrepCharStatPointers
				STA $6DDE
				LDA #>PrepCharStatPointers
				STA $6DDF
				PLA
				JMP Jump_Far0C
			; RAM far-call at $6ED5 (copied by Jump_Enter): swap to bank 0C, run
			; UpdateSprites_TwoFrames, swap back to bank 04. A, X, and Y pass through.
			Jump_CallSprites:
				JMP $6ED5
			Jump_CallOAM:
				LDA #<BattleClearOAM
				STA $6DDE
				LDA #>BattleClearOAM
				STA $6DDF
				JMP Jump_Far0C
			Jump_CallFrame:
				LDA #<BattleFrame
				STA $6DDE
				LDA #>BattleFrame
				STA $6DDF
				JMP Jump_Far0C
			Jump_CallPPU:
				LDA #<BattleUpdatePPU
				STA $6DDE
				LDA #>BattleUpdatePPU
				STA $6DDF
				JMP Jump_Far0C
			; Call the bank 0C routine whose address is in $6DDE from bank 04. The stub
			; is copied to RAM at $6E50 so it stays mapped across both bank swaps;
			; A, X, and Y pass through to the callee and back.
			Jump_Far0C:
				PHA
				TXA
				PHA
				TYA
				PHA
				LDX #$00
			Jump_FarCopy:
				LDA Jump_FarStub, X
				STA $6E50, X
				INX
				CPX #21
				BNE Jump_FarCopy
				PLA
				TAY
				PLA
				TAX
				PLA
				JMP $6E50
			Jump_FarStub:
				PHA
				LDA #$0C
				JSR SwapPRG_L
				PLA
				JSR $6E62
				PHA
				LDA #$04
				JSR SwapPRG_L
				PLA
				RTS
				JMP ($6DDE)

			; Swap back to bank 0C and return A from $6DC1 to the address the caller pushed.
			; This must run from RAM, and X and Y are still results for the caller.
			Jump_Return:
				LDA #$A9
				STA $6EB6
				LDA #$0C
				STA $6EB7
				LDA #$20
				STA $6EB8
				LDA #<SwapPRG_L
				STA $6EB9
				LDA #>SwapPRG_L
				STA $6EBA
				LDA #$AD
				STA $6EBB
				LDA #$C1
				STA $6EBC
				LDA #$6D
				STA $6EBD
				LDA #$60
				STA $6EBE
				JMP $6EB6

			Jump_Coords9:
				.byte $18, $58, $18, $38, $18, $78, $38, $58, $38, $38, $38, $78, $58, $58, $58, $38, $58, $78
			Jump_Coords4:
				.byte $18, $38, $18, $68, $58, $38, $58, $68
			Jump_Coords6:
				.byte $48, $58, $48, $38, $48, $78, $68, $58, $68, $38, $68, $78

			Jump_StrJump:
				.byte $93, $9E, $96, $99, $00
			Jump_StrCant:
				.byte $8C, $A4, $B1, $BE, $B7, $FF, $AD, $B8, $B0, $B3, $00
			""";
	}
}
