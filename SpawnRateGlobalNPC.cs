using System;
using Terraria;
using Terraria.ModLoader;

namespace customspawn
{
    public class SpawnRateGlobalNPC : GlobalNPC
    {
        public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
        {
            float rateMult = SpawnControlSystem.SpawnRateMultiplier;
            float maxMult = SpawnControlSystem.MaxSpawnsMultiplier;

            // Если хоть один множитель равен 0 — полностью отключаем спавн безопасно
            if (rateMult <= 0f || maxMult <= 0f)
            {
                maxSpawns = 0;
                return;
            }

            // В Terraria чем МЕНЬШЕ spawnRate, тем ЧАЩЕ спавн
            double newRate = spawnRate / (double)rateMult;
            spawnRate = (int)Math.Clamp(newRate, 1, int.MaxValue);

            double newMax = maxSpawns * (double)maxMult;
            // Ограничение сверху (например 200 — потолок активных NPC в Terraria, дальше бессмысленно и лагает)
            maxSpawns = (int)Math.Clamp(newMax, 0, 200);
        }
    }
}
