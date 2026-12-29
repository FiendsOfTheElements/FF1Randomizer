namespace FF1Lib
{
	
	public partial class FF1Rom : NesRom
	{
		const int LockpickingOffset = 0x9300;
		const int LutLockpicking = 0x9360;
		const int BankLockpicking = 0x1B;

		// lockpicking settings go in a LUT:
		// 0: lockpicking allowed in ToFR?
		// 1: locked floor in ToFR
		// 2: lockpicking level (set to 127 if lockpicking is disabled)
		// 3: lockpicking base class (thief by default)
		// 4: lockpicking promo class (ninja by default)

		// we save some bytes by pre-computing the promo class here rather than in ASM
		public void EnableLockpicking()
		{
			// put in the base hack: see 1B_9300_LockpickDoors.asm for more info

			// this part breaks out of the vanilla door-opening routine to a routine in bank 1B
			PutInBank(0x1F, 0xCE53, Blob.FromHex("AA9848A91B2003FE200093C00168A88AB0ED"));
			// this is the main lockpicking routine. Part of it is also used in the tracker for displaying loockpicking and go mode icons
			PutInBank(BankLockpicking,LockpickingOffset,Blob.FromHex("A0018A4A290348C902D034A2008645AE2560D023A548CD6193D005AD6093F030A9008D046EAA2068938A186940D0F6AD046E4901A8D019ADF96209048DF962A548CD6193D008ADF96209088DF962A00068AAA90E4C03FE00000000000000000001350E0107000000BD2661CD6293900DBD0061CD6393F009CD6493F004A900F002A901A80D046E8D046E60"));
		}

		public void SetLockpickingInToFR(bool lockpickingInToFR)
		{
			// Console.WriteLine($"LockpickingInToFR: {lockpickingInToFR}");
			int lp = lockpickingInToFR? 1 : 0;
			PutInBank(BankLockpicking, LutLockpicking, (byte)lp);
			// this sets the floor for the ToFR locked door; used to enable/disable lockpicking in ToFR
			// ToFRLockedFloor is set in TempleOfFiends.cs
			PutInBank(BankLockpicking, LutLockpicking+1, (byte)ToFRLockedFloor);
		}

		public void SetLockpickingLevel(int requiredLevel, bool lockpicking = true)
		{
			// Console.WriteLine($"Lockpicking: {lockpicking}");
			//overlay the level requirement
			if (lockpicking && requiredLevel > 0 && requiredLevel <= 50)
			{
				// level is stored zero based, so we need requiredLevel - 1

				PutInBank(BankLockpicking, LutLockpicking+2, (byte)(requiredLevel - 1));
			}
			else // lockpicking is off or we have a nonsensical lockpicking level
			{
				PutInBank(BankLockpicking, LutLockpicking+2, (byte)0x7F);
			}
		}

		public void SetLockpickingClass(int requiredClass)
		{
			if (requiredClass >= 0 && requiredClass < 6)
			{
				PutInBank(BankLockpicking, LutLockpicking+3, (byte)requiredClass);
				PutInBank(BankLockpicking, LutLockpicking+4, (byte)(requiredClass + 6));
			}
		}
	}
}
