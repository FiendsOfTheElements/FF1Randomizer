; Boss script counter and post-battle map return (ca65 reference)
;
; BossScriptCounter.cs installs the battle hooks for ShowBossScriptCounter.
; EncounterCounter.cs installs the independent map hooks for ShowEncounterCounter.
; The C# installers emit the ROM patches. Each .org below is a CPU address
; within the indicated bank. The blocks are not a contiguous ROM image.

SwapPRG_L             = $FE03
RebuildEnemyRoster    = $BBA4
BattleLogicLoop_DoCombat = $9452
BattleWaitForVBlank   = $F4A1
Battle_UpdatePPU_UpdateAudio_FixedBank = $F485
cur_bank              = $57

; PrepareEnemyFormation zeroes $6BB2-$6C8F on every battle entry.
roundUnits            = $6BB4
roundTens             = $6BB5
roundHundreds         = $6C8D
btl_enemyIDs          = $6BB7
btl_enemystats        = $6BD3
en_aimagpos           = $07
en_aiatkpos           = $08
btl_battletype        = $6C92
btl_enemycount        = $6C93

; Bank 0C. Surprise skips command selection on round 1. Both paths must
; update exactly once, even if the player backs up through the menus.
.org $941D
	JMP SurpriseRound
.org $9420
	JSR CommandRound

; Bank 1F. GameScreenTracking moved the original code to 1E:BB00.
; Return through the fixed bank so the original routines run in bank 0C.
.org $C708
CommandRound:
	JSR UpdateBossCounter
	JMP RebuildEnemyRoster
SurpriseRound:
	JSR UpdateBossCounter
	JMP BattleLogicLoop_DoCombat
UpdateBossCounter:
	LDA #$1B
	JSR SwapPRG_L
	JMP BossScriptCounter

; Bank 1B. Show round:spell:skill, starting at 1:0:0. Follow the first
; surviving boss in slot order. Empty slots contain $FF.
; Nametable destinations for the seven-tile field:
;   $20A6 groups and Chaos        $20E5 fiends
;   $20A2 large solo              $2122 small solo
;   $2126 small solo in a mixed formation (Garland)
.org $9B00
BossScriptCounter:
	LDX #0
FindBoss:
	LDY btl_enemyIDs,X
	BMI NextSlot
	LDA BossFlags,Y
	BNE FoundBoss
NextSlot:
	INX
	CPX #9
	BNE FindBoss

	; PrepareEnemyFormation clears the three spare bytes below.
	; A nonzero count means a boss was alive last round.
	LDA roundUnits
	ORA roundTens
	ORA roundHundreds
	BNE ClearLabel
ResumeBattle:
	LDA #$0C
	JMP SwapPRG_L

ClearLabel:
	LDA #0
	STA roundUnits
	STA roundTens
	STA roundHundreds
	JSR BattleWaitForVBlank
	LDA $2002
	LDA #$20
	STA $2006
	LDA #$A6
	STA $2006
	LDX #0
RestoreTile:
	LDA BackdropTiles,X
	STA $2007
	INX
	CPX #7
	BNE RestoreTile
	JMP FinishFrame

FoundBoss:
	; Increment once before command selection, including ambushes.
	; Saturate the three decimal digits at 999.
	INC roundUnits
	LDA roundUnits
	CMP #10
	BCC DrawCounter
	INC roundTens
	LDA roundTens
	CMP #10
	BCC ClearUnits
	INC roundHundreds
	LDA roundHundreds
	CMP #10
	BCC ClearTens
	LDA #9
	STA roundHundreds
	STA roundTens
	STA roundUnits
	BNE DrawCounter
ClearTens:
	LDA #0
	STA roundTens
ClearUnits:
	LDA #0
	STA roundUnits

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
	LDA ColonPattern,X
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
	LDA roundHundreds
	BNE Hundreds
	LDA #$FF
Hundreds:
	ORA #$80
	STA $2007
	LDA roundTens
	BNE Tens
	LDX roundHundreds
	BEQ Units
Tens:
	ORA #$80
	STA $2007
Units:
	LDA roundUnits
	ORA #$80
	STA $2007

	; Use the same slot masks as Enemy_DoAi, without advancing AI.
	PLA
	TAX
	LDY EnemyOffsets,X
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
	LDA roundTens
	ORA roundHundreds
	BNE FinishFrame
	LDA #$FF
	STA $2007
FinishFrame:
	; Reset scroll and let CallMusicPlay restore the battle bank.
	LDA #$0C
	STA cur_bank
	JMP Battle_UpdatePPU_UpdateAudio_FixedBank
.assert * <= $9D00, error, "Boss counter overlaps its tables"

; Bank 1B. The installer builds these tables from FF1Rom.Bosses and
; the selected battlefield. The first two tables index by ID and slot,
; respectively. Each enemy's battle stats occupy $14 bytes.
BossFlags     = $9D00   ; 128 bytes, 1 for a boss and 0 otherwise
EnemyOffsets  = $9D80   ; nine bytes, slot * $14
BackdropTiles = $9D90   ; seven bytes, 1F:F3B5..F3BB + 12, or zero for Modern
.org $9DA0
ColonPattern:
	.byte $00,$00,$18,$18,$00,$18,$18,$00
	.byte $FF,$FF,$FF,$FF,$FF,$FF,$FF,$FF

; Walking encounter counter and the return from NPC battles
;
; InTalkReenterMap (11:9618) resumes in bank $11 via SwapPRG_skip
; ($FE07), which leaves the previous bank in $60FC. It then jumps to
; DrawSMSprites. A LongJump at DrawSMSprites would restore that stale
; bank and freeze the game after Garland. Keep $E40F intact and redirect
; only the two normal map loops. See 11_8200_TalkRoutines.asm.
LongJump      = $D7C8
ClearOAM      = $C43C
DrawSMSprites = $E40F
mapflags      = $2D
sprindex      = $26
tmp           = $10

; Bank 1F. GameScreenTracking moved the original $CF55-$CF6F code to
; 1E:BB30. Its entry stub occupies $CF55-$CF5F.
.org $C109
	JSR MapCounterJump      ; overworld, replaces JSR ClearOAM
.org $C8F8
	JSR MapCounterJump      ; standard map, replaces JSR DrawSMSprites
.org $CF60
MapCounterJump:
	JSR LongJump
	.word DrawMapCounter
	.byte $0F

; Bank 0F. Draw the original sprites before appending the walking
; counter. $6FF2-$6FF9 holds encounters, colon and steps. $6FFD is
; the first digit tile, or zero when the map has no spare CHR row.
.org $A300
DrawMapCounter:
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
.assert * <= $A400, error, "Map counter overlaps its tables"
