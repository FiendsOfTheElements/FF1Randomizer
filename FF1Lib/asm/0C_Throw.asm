;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;
;;
;;  Throw command hooks (banks 0C, 1B, 1F)
;;
;;  This file documents the inline hex patches applied by EnableThrow in
;;  FF1Lib/Throw.cs. The bank 04 routines (MainSource), the RAM menu
;;  dispatcher (MenuSource), and PhaTrampoline live in FF1Lib/Throw.cs.
;;
;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;

; Bank 0C: after DrawLabel returns from bank 04, enter the command menu.
[$9A37 :: 0x31A37]
	JMP $9D0E
; 4C0E9D

; Bank 1F: DrawCommandBox flush redirects through Throw_AddCommand ($0C:94C3)
; so THROW is included in the same flush.
; $F710 when RUN has been replaced with WAIT; otherwise $F718.
[$F710 or $F718 :: 0x7F710 or 0x7F718]
	JMP $94C3
; 4CC394

; Bank 0C: choosing FIGHT clears X so bit 7 of the effect byte is not set,
; then jumps to the stub at $ADC1 to record a normal attack command.
[$94F0 :: 0x314F0]
	LDX #$00
	JMP $ADC1
; A2004CC1AD

[$ADC1 :: 0x32DC1]
	LDA #$04
	JMP $935D
; A9044C5D93

; Bank 0C: guaranteed-miss check (roll == 200) calls the gate at $AD2E so a
; throw still hits.
[$A7EE :: 0x327EE]
	JSR $AD2E
	NOP
; 202EADEA

; Bank 0C: hit damage addition calls the injector at $AD3D to substitute the
; throw damage total when $6DC3 == 1.
[$A857 :: 0x32857]
	JSR $AD3D
; 203DAD

; Bank 0C: miss gate and damage injector.
; The stat loader returns to $AD2C with A=0 (N=0), so BPL skips both blocks.
[$AD2C :: 0x32D2C]
	BPL $AD57                   ; skip gate and injector on stat-loader return
Throw_MissGate:
	CMP #200                    ; roll == 200?
	BNE Throw_HitContinue       ; no -> hit
	LDA $6DC3                   ; throw active?
	BNE Throw_HitContinue       ; yes -> auto-hit
	RTS                         ; normal miss
Throw_HitContinue:
	PLA                         ; discard JSR return address
	PLA
	JMP $A7F5                   ; continue hit path

Throw_DamageInject:
	LDA $6DC3
	CMP #$01
	BNE Throw_DamageNormal
	LDA $6DDE                   ; throw damage low
	STA $6860                   ; mathbuf_dmg low
	LDA $6DDF                   ; throw damage high
	STA $6861                   ; mathbuf_dmg high
	DEC $6DC3                   ; mark throw damage injected
Throw_DamageNormal:
	TXA                         ; original instruction at $A857
	JMP $AE7B                   ; original call target
; 1029C9C8D006ADC36DD0016068684CF5A7ADC36DC901D00FADDE6D8D6068ADDF6D8D6168CEC36D8A4C7BAE

; Bank 1B: stat loader return ($9465 originally begins with LDA #$AD).
; Redirect to clear throw scratch, then return to bank 0C at $AD2C.
[$9465 :: 0x6D465]
	JMP $9470
; 4C7094

[$9470 :: 0x6D470]
	LDA #$00
	STA $6DC3                   ; clear throw flag
	STA $6DDE                   ; clear throw damage low
	STA $6DDF                   ; clear throw damage high
	LDA #$AD
	PHA
	LDA #$2B
	PHA
	LDA #$0C
	JMP SwapPRG_L               ; $FE03 -> returns to $0C:AD2C with A=0
; A9008DC36D8DDE6D8DDF6DA9AD48A92B48A90C4C03FE
