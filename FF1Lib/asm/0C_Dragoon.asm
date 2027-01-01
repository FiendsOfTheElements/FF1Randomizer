;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;
;;
;;  Dragoon (JUMP) hooks (banks 04, 0C, 1F)
;;
;;  This file documents the inline hex patches applied by EnableDragoon in
;;  FF1Lib/Dragoon.cs. The bank 04 routines (JumpMainSource) and the RAM
;;  stubs (JumpMenuSource, JumpDrawStubSource,
;;  JumpValidStubSource) live in FF1Lib/Dragoon.cs. PhaTrampoline is in
;;  FF1Lib/Throw.cs.
;;
;;  When THROW is not installed, EnableDragoon also writes the shared miss
;;  gate, damage injector, and stat-loader hooks documented in
;;  FF1Lib/asm/0C_Throw.asm, plus the $9A37 and command-box flush jumps
;;  below.
;;
;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;

; Bank 04: sprite far-call image. Jump_Enter copies it to RAM $6ED5, and
; Jump_CallSprites jumps there. Bank 04 code calls UpdateSprites_TwoFrames in
; bank 0C and gets control back in bank 04. A, X, and Y are preserved.
[$94A0 :: 0x114A0]
	PHA
	TXA
	PHA
	TYA
	PHA
	LDA #$0C
	JSR SwapPRG_L               ; $FE03
	JSR UpdateSprites_TwoFrames ; $9ECB
	LDA #$04
	JSR SwapPRG_L
	PLA
	TAY
	PLA
	TAX
	PLA
	RTS
; 488A489848A90C2003FE20CB9EA9042003FE68A868AA6860

; Bank 04: turn-gate trampoline image ($94B8), copied to RAM $6EF0.
; PhaTrampoline(0x8B58, saveA: true) jumps to Jump_DoTurnGate in bank 04.

; Bank 0C: after DrawLabel returns from bank 04, enter the command menu.
[$9A37 :: 0x31A37]
	JMP $9D0E
; 4C0E9D

; Bank 1F: the DrawCommandBox flush goes through Jump_AddCommand ($0C:94C3),
; so JUMP is drawn in the same flush. Only written when THROW did not already
; write it. $F710 when RUN has been replaced with WAIT; otherwise $F718.
[$F710 or $F718 :: 0x7F710 or 0x7F718]
	JMP $94C3
; 4CC394

; Bank 0C: every JSR DrawCharacter becomes a JSR to the hide-sprite stub in
; RAM. That stub clears the sprite of an airborne character and runs the
; normal DrawCharacter for everyone else.
[every JSR $9910 in bank 0C]
	JSR $6E8E
; 208E6E

; Bank 0C: DoBattleRound calls the turn gate instead of Battle_DoTurn.
; The gate skips the airborne character's turn, runs takeoff, or falls
; through to Battle_DoTurn ($A352).
[$A1BF :: 0x321BF]
	JSR $6EF0
; 20F06E

; Bank 04: trampoline images ($9420), copied by Jump_Enter to RAM $6E65.
; Each PhaTrampoline switches to bank 04 through SwapPRG_L ($FE03).
;   $6E65 -> $8B5B Jump_EnemyTarget      (saves A)
;   $6E71 -> $8B5E Jump_EnemyAreaSpell   (saves A)
;   $6E7D -> $8B61 Jump_SpellGate
; Bank 04 returns to bank 0C through the RAM tail at $6EB6.

; Bank 0C: GetRandomPlayerTarget. After the vanilla AND #$01 check, go to
; the RAM trampoline. Bank 04 skips airborne players and, if no valid target
; remains, discards the saved registers and the caller's return address to
; end the enemy's physical attack or single-target spell.
[$B356 :: 0x33356]
	JMP $6E65
; 4C656E

; Bank 0C: Battle_CastMagicOnPlayer_NoLoad. Skip both the spell effect and
; saving defender stats if the defender is airborne when the spell resolves.
[$B5B0 :: 0x335B0]
	JMP $6E7D
; 4C7D6E

; Bank 0C: Battle_CastMagicOnAllPlayers. Replaces AND #$03 / BNE @Next.
; Skip dead, stoned, and airborne players before flashing the defender.
[$B5C5 :: 0x335C5]
	JMP $6E71
	NOP
; 4C716EEA

; Bank 0C: Battle_PlMag_IsPlayerValid. Go to the RAM validity stub so an
; airborne player is not a valid magic target.
[$B430 :: 0x33430]
	JMP $6EC0
; 4CC06E

; Bank 0C: TargetOnePlayer's IsPlayerValid check (only when it is still
; vanilla LDY #$01 at $9659).
[$9659 :: 0x31659]
	JMP $6EC0
; 4CC06E
