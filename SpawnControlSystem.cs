using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace customspawn
{
    public class SpawnControlSystem : ModSystem
    {
        public static float SpawnRateMultiplier { get; private set; } = 1f;
        public static float MaxSpawnsMultiplier { get; private set; } = 1f;

        public static void SetValues(float spawnRate, float maxSpawns, bool sync = true)
        {
            SpawnRateMultiplier = ClampSafe(spawnRate);
            MaxSpawnsMultiplier = ClampSafe(maxSpawns);

            if (sync && Main.netMode != NetmodeID.SinglePlayer)
            {
                CustomSpawnControl.SendSyncPacket(SpawnRateMultiplier, MaxSpawnsMultiplier);
            }
        }

        public static float ClampSafe(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return CustomSpawnControl.MaxSafeMultiplier;

            return Math.Clamp(value, 0f, CustomSpawnControl.MaxSafeMultiplier);
        }

        public override void OnWorldLoad()
        {
            SpawnRateMultiplier = 1f;
            MaxSpawnsMultiplier = 1f;
        }
    }

    // Синхронизация при заходе нового игрока на сервер
    public class SpawnControlPlayer : ModPlayer
    {
        public override void OnEnterWorld()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                // Запрашивать не обязательно, сервер при изменении сам разошлёт,
                // но при первом входе можно оставить 1x или синхронизировать через SyncPlayer.
            }
        }

        public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
        {
            if (Main.netMode == NetmodeID.Server && newPlayer)
            {
                ModPacket packet = Mod.GetPacket();
                packet.Write(CustomSpawnControl.SyncSpawnSettingsPacket);
                packet.Write(SpawnControlSystem.SpawnRateMultiplier);
                packet.Write(SpawnControlSystem.MaxSpawnsMultiplier);
                packet.Send(toWho, fromWho);
            }
        }
    }
}
