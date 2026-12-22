using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Globalization;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace customspawn
{
    public class SpawnControlUISystem : ModSystem
    {
        private UserInterface _userInterface;
        private SpawnControlUIState _uiState;
        private GameTime _lastUpdateUiGameTime;

        public override void Load()
        {
            if (Main.dedServ) return;

            _uiState = new SpawnControlUIState();
            _uiState.Activate();
            _userInterface = new UserInterface();
            _userInterface.SetState(_uiState);
        }

        public override void Unload()
        {
            _uiState = null;
            _userInterface = null;
        }

        public override void UpdateUI(GameTime gameTime)
        {
            _lastUpdateUiGameTime = gameTime;
            if (Main.playerInventory && _userInterface?.CurrentState != null)
            {
                _userInterface.Update(gameTime);
            }
            else if (SpawnSliderRow.AnyEditing)
            {
                SpawnSliderRow.ClearAllFocus();
            }
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int inventoryIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Inventory"));
            if (inventoryIndex != -1)
            {
                layers.Insert(inventoryIndex + 1, new LegacyGameInterfaceLayer(
                    "customspawn: UI",
                    delegate
                    {
                        if (Main.playerInventory && _lastUpdateUiGameTime != null && _userInterface?.CurrentState != null)
                        {
                            _userInterface.Draw(Main.spriteBatch, _lastUpdateUiGameTime);
                        }
                        return true;
                    },
                    InterfaceScaleType.UI)
                );
            }
        }
    }

    internal static class PixelUIHelper
    {
        public static void DrawPixelPlaque(SpriteBatch spriteBatch, Rectangle rect, Color bgColor, Color borderColor, Color topHighlight)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            int x = rect.X;
            int y = rect.Y;
            int w = rect.Width;
            int h = rect.Height;

            if (w < 8 || h < 8) return;

            // Внешняя рамка (скругление 2px: углы 2x2 срезаны)
            spriteBatch.Draw(px, new Rectangle(x + 2, y, w - 4, 2), borderColor);
            spriteBatch.Draw(px, new Rectangle(x + 2, y + h - 2, w - 4, 2), borderColor);
            spriteBatch.Draw(px, new Rectangle(x, y + 2, 2, h - 4), borderColor);
            spriteBatch.Draw(px, new Rectangle(x + w - 2, y + 2, 2, h - 4), borderColor);

            // Внутренние пиксели скругления
            spriteBatch.Draw(px, new Rectangle(x + 2, y + 2, 2, 2), borderColor);
            spriteBatch.Draw(px, new Rectangle(x + w - 4, y + 2, 2, 2), borderColor);
            spriteBatch.Draw(px, new Rectangle(x + 2, y + h - 4, 2, 2), borderColor);
            spriteBatch.Draw(px, new Rectangle(x + w - 4, y + h - 4, 2, 2), borderColor);

            // Основная заливка внутри рамки
            spriteBatch.Draw(px, new Rectangle(x + 4, y + 2, w - 8, h - 4), bgColor);
            spriteBatch.Draw(px, new Rectangle(x + 2, y + 4, 2, h - 8), bgColor);
            spriteBatch.Draw(px, new Rectangle(x + w - 4, y + 4, 2, h - 8), bgColor);

            // Верхний пиксельный блик
            if (topHighlight.A > 0)
            {
                spriteBatch.Draw(px, new Rectangle(x + 4, y + 2, w - 8, 2), topHighlight);
            }
        }
    }

    public class SpawnControlUIState : UIState
    {
        private UIPanel _panel;
        private UIText _headerTitle;
        private UIElement _toggleButton;

        private UIElement _content;
        private SpawnSliderRow _rateRow;
        private SpawnSliderRow _maxRow;
        private readonly List<(UIPanel panel, UIText text, float value, Color accent)> _presetButtons = new();

        private bool _isCollapsed;
        private float _animProgress = 1f; // 1 = полностью открыто, 0 = свёрнуто

        private const float ExpandedHeight = 148f;
        private const float CollapsedHeight = 36f;

        public override void OnInitialize()
        {
            _panel = new UIPanel();
            _panel.SetPadding(10);
            _panel.Left.Set(600f, 0f);
            _panel.Top.Set(20f, 0f);
            _panel.Width.Set(286f, 0f);
            _panel.Height.Set(ExpandedHeight, 0f);
            _panel.OverflowHidden = true;
            _panel.BackgroundColor = new Color(33, 43, 79, 225);
            _panel.BorderColor = new Color(18, 22, 42, 240);

            // Шапка (всегда видна)
            _headerTitle = new UIText("Spawn Control", 0.78f);
            _headerTitle.Left.Set(2f, 0f);
            _headerTitle.Top.Set(1f, 0f);
            _panel.Append(_headerTitle);

            // Кнопка сворачивания — пиксельная скруглённая кнопка с шевроном
            _toggleButton = new UIElement();
            _toggleButton.Width.Set(22f, 0f);
            _toggleButton.Height.Set(22f, 0f);
            _toggleButton.HAlign = 1f;
            _toggleButton.Top.Set(-3f, 0f);

            _toggleButton.OnLeftClick += (evt, element) =>
            {
                _isCollapsed = !_isCollapsed;
                if (_isCollapsed) SpawnSliderRow.ClearAllFocus();
                SoundEngine.PlaySound(SoundID.MenuTick);
            };
            _panel.Append(_toggleButton);

            // Контейнер для всего сворачиваемого содержимого
            _content = new UIElement();
            _content.Left.Set(0f, 0f);
            _content.Top.Set(24f, 0f);
            _content.Width.Set(266f, 0f);
            _content.Height.Set(110f, 0f);
            _panel.Append(_content);

            _rateRow = new SpawnSliderRow(
                "Rate",
                () => SpawnControlSystem.SpawnRateMultiplier,
                val => SpawnControlSystem.SetValues(val, SpawnControlSystem.MaxSpawnsMultiplier)
            );
            _rateRow.Top.Set(0f, 0f);
            _content.Append(_rateRow);

            _maxRow = new SpawnSliderRow(
                "Max",
                () => SpawnControlSystem.MaxSpawnsMultiplier,
                val => SpawnControlSystem.SetValues(SpawnControlSystem.SpawnRateMultiplier, val)
            );
            _maxRow.Top.Set(34f, 0f);
            _content.Append(_maxRow);

            // Ряд из 4 системных пресетов: x0, x1, x10, x100
            (string label, float value, Color accent)[] presets =
            {
                ("x0", 0f, new Color(110, 185, 255)),
                ("x1", 1f, new Color(74, 156, 245)),
                ("x10", 10f, new Color(245, 200, 70)),
                ("x100", 100f, new Color(245, 78, 86))
            };

            float btnW = 60f;
            float gap = 8f;
            for (int i = 0; i < presets.Length; i++)
            {
                var p = presets[i];
                UIPanel btn = new();
                btn.SetPadding(0);
                btn.Width.Set(btnW, 0f);
                btn.Height.Set(24f, 0f);
                btn.Left.Set(i * (btnW + gap), 0f);
                btn.Top.Set(74f, 0f);
                btn.BackgroundColor = new Color(40, 52, 92, 230);
                btn.BorderColor = new Color(20, 26, 50, 240);

                UIText txt = new(p.label, 0.78f);
                txt.HAlign = 0.5f;
                txt.VAlign = 0.5f;
                btn.Append(txt);

                btn.OnLeftClick += (evt, element) =>
                {
                    SpawnSliderRow.ClearAllFocus();
                    SpawnControlSystem.SetValues(p.value, p.value);
                    SoundEngine.PlaySound(SoundID.MenuTick);
                };

                _presetButtons.Add((btn, txt, p.value, p.accent));
                _content.Append(btn);
            }

            Append(_panel);
            Recalculate();
        }

        public override void Update(GameTime gameTime)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            float target = _isCollapsed ? 0f : 1f;
            float speed = 10f;

            float prevProgress = _animProgress;
            _animProgress = MathHelper.Lerp(_animProgress, target, Math.Clamp(dt * speed, 0f, 1f));
            if (Math.Abs(_animProgress - target) < 0.002f)
                _animProgress = target;

            if (Math.Abs(_animProgress - prevProgress) > 0.0001f)
            {
                float eased = 1f - (1f - _animProgress) * (1f - _animProgress);
                float currentHeight = MathHelper.Lerp(CollapsedHeight, ExpandedHeight, eased);
                _panel.Height.Set(currentHeight, 0f);
                Recalculate();
            }

            foreach (var (panel, text, value, accent) in _presetButtons)
            {
                bool isActive =
                    Math.Abs(SpawnControlSystem.SpawnRateMultiplier - value) < 0.05f &&
                    Math.Abs(SpawnControlSystem.MaxSpawnsMultiplier - value) < 0.05f;
                bool isHovered = !_isCollapsed && panel.ContainsPoint(Main.MouseScreen);

                Color targetBg = isActive
                    ? Color.Lerp(new Color(40, 52, 92, 240), accent, 0.45f)
                    : (isHovered ? Color.Lerp(new Color(48, 62, 108, 240), accent, 0.25f) : new Color(36, 48, 84, 230));

                Color targetBorder = isActive ? accent : (isHovered ? accent * 0.7f : new Color(20, 26, 50, 240));

                panel.BackgroundColor = Color.Lerp(panel.BackgroundColor, targetBg, Math.Clamp(dt * 14f, 0f, 1f));
                panel.BorderColor = Color.Lerp(panel.BorderColor, targetBorder, Math.Clamp(dt * 14f, 0f, 1f));
                text.TextColor = isActive ? Color.White : Color.LightGray;
            }

            if (!_isCollapsed || _animProgress > 0.05f)
                base.Update(gameTime);
            else
                _toggleButton.Update(gameTime);

            if (_panel.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;
        }

        public override void Draw(SpriteBatch spriteBatch)
        {
            base.Draw(spriteBatch);

            // Кнопка сворачивания — пиксельная скруглённая плашка
            CalculatedStyle btnDims = _toggleButton.GetDimensions();
            bool hovered = _toggleButton.ContainsPoint(Main.MouseScreen);
            Texture2D px = TextureAssets.MagicPixel.Value;

            Rectangle btnRect = new((int)btnDims.X, (int)btnDims.Y, 22, 22);
            Color bgCol = hovered ? new Color(72, 95, 160, 225) : new Color(40, 52, 92, 200);
            Color borderCol = hovered ? new Color(135, 198, 255, 235) : new Color(18, 22, 42, 235);
            Color highlightCol = hovered ? Color.White * 0.12f : Color.White * 0.06f;

            PixelUIHelper.DrawPixelPlaque(spriteBatch, btnRect, bgCol, borderCol, highlightCol);

            // Пиксельный шеврон (вверх = открыто, вниз = свёрнуто)
            int cx = (int)(btnDims.X + btnDims.Width / 2f);
            int cy = (int)(btnDims.Y + btnDims.Height / 2f);
            Color iconCol = hovered ? Color.White : new Color(205, 220, 255);

            bool pointingUp = !_isCollapsed;
            int dir = pointingUp ? 1 : -1;
            int startY = pointingUp ? cy - 2 : cy + 2;

            spriteBatch.Draw(px, new Rectangle(cx - 1, startY, 2, 2), iconCol);
            spriteBatch.Draw(px, new Rectangle(cx - 3, startY + 2 * dir, 2, 2), iconCol);
            spriteBatch.Draw(px, new Rectangle(cx + 1, startY + 2 * dir, 2, 2), iconCol);
            spriteBatch.Draw(px, new Rectangle(cx - 5, startY + 4 * dir, 2, 2), iconCol);
            spriteBatch.Draw(px, new Rectangle(cx + 3, startY + 4 * dir, 2, 2), iconCol);
        }
    }

    public class SpawnSliderRow : UIElement
    {
        private static SpawnSliderRow _focusedRow;
        public static bool AnyEditing => _focusedRow != null;

        public static void ClearAllFocus()
        {
            if (_focusedRow != null)
            {
                _focusedRow.CommitInput();
                _focusedRow = null;
            }
        }

        private readonly string _label;
        private readonly Func<float> _getter;
        private readonly Action<float> _setter;

        private bool _isDraggingSlider;
        private string _inputText = "";

        private const float LabelWidth = 44f;
        private const float SliderWidth = 136f;
        private const float InputWidth = 74f;
        private const float RowHeight = 28f;

        private bool IsEditing => _focusedRow == this;

        public SpawnSliderRow(string label, Func<float> getter, Action<float> setter)
        {
            _label = label;
            _getter = getter;
            _setter = setter;
            Width.Set(264f, 0f);
            Height.Set(RowHeight, 0f);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            CalculatedStyle dims = GetDimensions();

            Rectangle sliderHitbox = new((int)(dims.X + LabelWidth - 6), (int)(dims.Y + 2), (int)SliderWidth + 12, 24);
            Rectangle inputRect = new((int)(dims.X + LabelWidth + SliderWidth + 10), (int)(dims.Y + 2), (int)InputWidth, 24);

            // Перетаскивание ползунка
            if (Main.mouseLeft && !IsEditing)
            {
                if (!_isDraggingSlider && sliderHitbox.Contains(Main.mouseX, Main.mouseY))
                {
                    _isDraggingSlider = true;
                }
            }
            else
            {
                _isDraggingSlider = false;
            }

            if (_isDraggingSlider)
            {
                float ratio = Math.Clamp((Main.mouseX - (dims.X + LabelWidth)) / SliderWidth, 0f, 1f);
                float value = (float)Math.Round(ratio * CustomSpawnControl.SliderMax, 1);
                _setter(value);
            }

            // Клик по полю ввода
            if (Main.mouseLeft && Main.mouseLeftRelease)
            {
                if (inputRect.Contains(Main.mouseX, Main.mouseY))
                {
                    if (_focusedRow != null && _focusedRow != this)
                        _focusedRow.CommitInput();

                    _focusedRow = this;
                    _inputText = _getter().ToString("0.##", CultureInfo.InvariantCulture);
                    Main.clrInput();
                    SoundEngine.PlaySound(SoundID.MenuOpen);
                }
                else if (IsEditing)
                {
                    CommitInput();
                }
            }

            // Обработка текста, когда поле в фокусе
            if (IsEditing)
            {
                PlayerInput.WritingText = true;
                Main.blockInput = true;
                Main.instance.HandleIME();

                string newText = Main.GetInputText(_inputText);
                if (newText != _inputText)
                {
                    string filtered = "";
                    bool hasDot = false;
                    foreach (char c in newText)
                    {
                        if (char.IsDigit(c))
                        {
                            filtered += c;
                        }
                        else if ((c == '.' || c == ',') && !hasDot)
                        {
                            filtered += '.';
                            hasDot = true;
                        }
                    }
                    if (filtered.Length <= 7)
                        _inputText = filtered;
                }

                if (Main.keyState.IsKeyDown(Keys.Enter) && !Main.oldKeyState.IsKeyDown(Keys.Enter))
                {
                    CommitInput();
                    SoundEngine.PlaySound(SoundID.MenuTick);
                }
                else if (Main.keyState.IsKeyDown(Keys.Escape) && !Main.oldKeyState.IsKeyDown(Keys.Escape))
                {
                    _focusedRow = null;
                    Main.blockInput = false;
                    SoundEngine.PlaySound(SoundID.MenuClose);
                }
            }
        }

        private void CommitInput()
        {
            if (_focusedRow == this)
            {
                _focusedRow = null;
                Main.blockInput = false;
            }

            string cleaned = _inputText.Replace(',', '.').Trim();
            if (float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
            {
                _setter(parsed);
            }
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            CalculatedStyle dims = GetDimensions();
            float currentValue = _getter();
            Texture2D px = TextureAssets.MagicPixel.Value;

            // 1. Подпись слева
            Utils.DrawBorderStringFourWay(
                spriteBatch,
                FontAssets.MouseText.Value,
                _label,
                dims.X,
                dims.Y + 4,
                Color.White,
                Color.Black,
                Vector2.Zero,
                0.82f
            );

            Color chaosColor = GetChaosColor(currentValue);

            // 2. Скруглённая пиксельная полоса ползунка с тенью, свечением и бликом
            int barX = (int)(dims.X + LabelWidth);
            int barY = (int)(dims.Y + 11f);
            int barW = (int)SliderWidth;
            int barH = 6;
            float fillRatio = Math.Clamp(currentValue / CustomSpawnControl.SliderMax, 0f, 1f);

            DrawRoundedRect(spriteBatch, new Rectangle(barX, barY + 2, barW, barH), Color.Black * 0.35f);
            DrawRoundedRect(spriteBatch, new Rectangle(barX - 1, barY - 1, barW + 2, barH + 2), new Color(10, 14, 28, 255));
            DrawRoundedRect(spriteBatch, new Rectangle(barX, barY, barW, barH), new Color(24, 33, 60, 255));
            spriteBatch.Draw(px, new Rectangle(barX + 1, barY, barW - 2, 2), Color.Black * 0.28f);

            if (fillRatio > 0f)
            {
                int fillW = Math.Max(4, (int)Math.Round(barW * fillRatio));
                Color fillBase = _isDraggingSlider ? Color.Lerp(chaosColor, Color.White, 0.18f) : chaosColor;

                DrawRoundedRect(spriteBatch, new Rectangle(barX - 1, barY - 1, fillW + 2, barH + 2), fillBase * 0.26f);
                DrawRoundedRect(spriteBatch, new Rectangle(barX, barY, fillW, barH), fillBase);
                spriteBatch.Draw(px, new Rectangle(barX + 1, barY, Math.Max(0, fillW - 2), 2), Color.White * 0.35f);
                spriteBatch.Draw(px, new Rectangle(barX + 1, barY + barH - 2, Math.Max(0, fillW - 2), 1), Color.Black * 0.25f);
            }

            // 3. Скруглённый пиксельный бегунок
            int knobCX = (int)Math.Round(barX + barW * fillRatio);
            int knobCY = barY + barH / 2;

            Color knobBorder = new Color(12, 16, 32, 255);
            Color knobFill = _isDraggingSlider
                ? Color.Lerp(chaosColor, Color.White, 0.42f)
                : Color.Lerp(chaosColor, Color.White, 0.22f);
            Color glowColor = chaosColor;

            DrawRoundedRect(spriteBatch, new Rectangle(knobCX - 4, knobCY - 5, 10, 14), Color.Black * 0.42f);

            float glowAlpha = _isDraggingSlider ? 0.42f : 0.22f;
            DrawRoundedRect(spriteBatch, new Rectangle(knobCX - 7, knobCY - 9, 14, 18), glowColor * (glowAlpha * 0.55f));
            DrawRoundedRect(spriteBatch, new Rectangle(knobCX - 6, knobCY - 8, 12, 16), glowColor * glowAlpha);

            DrawRoundedRect(spriteBatch, new Rectangle(knobCX - 5, knobCY - 7, 10, 14), knobBorder);
            DrawRoundedRect(spriteBatch, new Rectangle(knobCX - 4, knobCY - 6, 8, 12), knobFill);

            spriteBatch.Draw(px, new Rectangle(knobCX - 3, knobCY - 5, 6, 2), Color.White * 0.55f);
            spriteBatch.Draw(px, new Rectangle(knobCX - 3, knobCY - 3, 2, 5), Color.White * 0.22f);
            spriteBatch.Draw(px, new Rectangle(knobCX - 3, knobCY + 4, 6, 2), Color.Black * 0.28f);

            // 4. Поле ввода числа справа
            Rectangle inputRect = new((int)(dims.X + LabelWidth + SliderWidth + 10), (int)(dims.Y + 1), (int)InputWidth, 24);
            Color boxBg = IsEditing ? new Color(60, 78, 130, 245) : new Color(26, 35, 65, 235);
            Utils.DrawInvBG(spriteBatch, inputRect, boxBg);

            string display = IsEditing ? (_inputText + (Main.GameUpdateCount / 20 % 2 == 0 ? "|" : "")) : $"x{currentValue:0.#}";
            Vector2 textSize = FontAssets.MouseText.Value.MeasureString(display) * 0.78f;
            Vector2 textPos = new(
                inputRect.X + (inputRect.Width - textSize.X) / 2f,
                inputRect.Y + (inputRect.Height - textSize.Y) / 2f + 2f
            );

            Utils.DrawBorderStringFourWay(
                spriteBatch,
                FontAssets.MouseText.Value,
                display,
                textPos.X,
                textPos.Y,
                IsEditing ? Color.Yellow : Color.White,
                Color.Black,
                Vector2.Zero,
                0.78f
            );
        }

        private static void DrawRoundedRect(SpriteBatch spriteBatch, Rectangle rect, Color color)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            spriteBatch.Draw(px, new Rectangle(rect.X, rect.Y + 1, rect.Width, rect.Height - 2), color);
            spriteBatch.Draw(px, new Rectangle(rect.X + 1, rect.Y, rect.Width - 2, 1), color);
            spriteBatch.Draw(px, new Rectangle(rect.X + 1, rect.Bottom - 1, rect.Width - 2, 1), color);
        }

        private static Color GetChaosColor(float value)
        {
            Color calmBlue = new(74, 156, 245);   // x0 - x1
            Color warmYellow = new(245, 200, 70); // ~x25 - x50
            Color dangerRed = new(245, 78, 86);   // x100+

            if (value <= 1f)
                return calmBlue;

            if (value <= 50f)
                return Color.Lerp(calmBlue, warmYellow, (value - 1f) / 49f);

            float highT = Math.Clamp((value - 50f) / 50f, 0f, 1f);
            return Color.Lerp(warmYellow, dangerRed, highT);
        }
    }
}
