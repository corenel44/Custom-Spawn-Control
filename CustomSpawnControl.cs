using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace customspawn
{
    public class CustomSpawnControl : Mod
    {
        public const byte SyncSpawnSettingsPacket = 0;

        // Безопасные лимиты, чтобы не сломать движок Terraria (деление на 0 / переполнение int)
        public const float MaxSafeMultiplier = 10000f;
        public const float SliderMax = 100f;

        public override void HandlePacket(BinaryReader reader, int whoAmI)
        {
            byte msgType = reader.ReadByte();
            if (msgType == SyncSpawnSettingsPacket)
            {
                float rate = reader.ReadSingle();
                float max = reader.ReadSingle();

                SpawnControlSystem.SetValues(rate, max, sync: false);

                // Если пакет пришёл на сервер — рассылаем всем остальным клиентам
                if (Main.netMode == NetmodeID.Server)
                {
                    SendSyncPacket(rate, max, ignoreClient: whoAmI);
                }
            }
        }

        public static void SendSyncPacket(float rate, float max, int ignoreClient = -1)
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
                return;

            ModPacket packet = ModContent.GetInstance<CustomSpawnControl>().GetPacket();
            packet.Write(SyncSpawnSettingsPacket);
            packet.Write(rate);
            packet.Write(max);
            packet.Send(toClient: -1, ignoreClient: ignoreClient);
        }
    }
}
