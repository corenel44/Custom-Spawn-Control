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
                // Если закрыли инвентарь во время ввода — снимаем фокус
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

    public class SpawnControlUIState : UIState
    {
        private UIPanel _panel;
        private SpawnSliderRow _rateRow;
        private SpawnSliderRow _maxRow;
        private UIPanel _resetButton;
        private UIText _resetText;

        public override void OnInitialize()
        {
            _panel = new UIPanel();
            _panel.SetPadding(10);
            _panel.Left.Set(20f, 0f);
            _panel.Top.Set(270f, 0f);
            _panel.Width.Set(286f, 0f);
            _panel.Height.Set(118f, 0f);
            // Мягкая ванильная палитра
            _panel.BackgroundColor = new Color(33, 43, 79, 225);
            _panel.BorderColor = new Color(18, 22, 42, 240);

            _rateRow = new SpawnSliderRow(
                "Rate",
                () => SpawnControlSystem.SpawnRateMultiplier,
                val => SpawnControlSystem.SetValues(val, SpawnControlSystem.MaxSpawnsMultiplier)
            );
            _rateRow.Top.Set(0f, 0f);
            _panel.Append(_rateRow);

            _maxRow = new SpawnSliderRow(
                "Max",
                () => SpawnControlSystem.MaxSpawnsMultiplier,
                val => SpawnControlSystem.SetValues(SpawnControlSystem.SpawnRateMultiplier, val)
            );
            _maxRow.Top.Set(34f, 0f);
            _panel.Append(_maxRow);

            // Кнопка сброса до ванильных значений (x1)
            _resetButton = new UIPanel();
            _resetButton.SetPadding(0);
            _resetButton.Width.Set(110f, 0f);
            _resetButton.Height.Set(24f, 0f);
            _resetButton.HAlign = 0.5f;
            _resetButton.Top.Set(72f, 0f);
            _resetButton.BackgroundColor = new Color(49, 64, 112, 230);
            _resetButton.BorderColor = new Color(25, 32, 60, 240);

            _resetText = new UIText("Reset (x1)", 0.78f);
            _resetText.HAlign = 0.5f;
            _resetText.VAlign = 0.5f;
            _resetButton.Append(_resetText);

            _resetButton.OnLeftClick += (evt, element) =>
            {
                SpawnSliderRow.ClearAllFocus();
                SpawnControlSystem.SetValues(1f, 1f);
                SoundEngine.PlaySound(SoundID.MenuTick);
            };

            _resetButton.OnMouseOver += (evt, element) =>
            {
                _resetButton.BackgroundColor = new Color(70, 92, 155, 245);
                SoundEngine.PlaySound(SoundID.MenuTick);
            };

            _resetButton.OnMouseOut += (evt, element) =>
            {
                _resetButton.BackgroundColor = new Color(49, 64, 112, 230);
            };

            _panel.Append(_resetButton);
            Append(_panel);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (_panel.ContainsPoint(Main.MouseScreen))
            {
                Main.LocalPlayer.mouseInterface = true;
            }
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
                // Фильтруем только цифры, точку и запятую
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

            // 2. Ровная тонкая полоса ползунка
            float barX = dims.X + LabelWidth;
            float barY = dims.Y + 11f; // строго по центру строки
            float barHeight = 6f;
            float fillRatio = Math.Clamp(currentValue / CustomSpawnControl.SliderMax, 0f, 1f);

            // Внешняя тёмная окантовка (1px)
            Rectangle borderRect = new((int)barX - 1, (int)barY - 1, (int)SliderWidth + 2, (int)barHeight + 2);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, borderRect, new Color(10, 14, 28, 255));

            // Фон полосы
            Rectangle bgRect = new((int)barX, (int)barY, (int)SliderWidth, (int)barHeight);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, bgRect, new Color(26, 35, 64, 255));

            // Заполненная часть
            if (fillRatio > 0f)
            {
                int fillWidth = (int)Math.Round(SliderWidth * fillRatio);
                Rectangle fillRect = new((int)barX, (int)barY, fillWidth, (int)barHeight);
                spriteBatch.Draw(TextureAssets.MagicPixel.Value, fillRect, new Color(90, 175, 255, 255));
            }

            // 3. Ровный, аккуратный вертикальный бегунок строго по центру (как в настройках)
            int knobCenterX = (int)Math.Round(barX + SliderWidth * fillRatio);
            int knobCenterY = (int)Math.Round(barY + barHeight / 2f);

            // Тёмная рамка вокруг бегунка
            Rectangle knobBorder = new(knobCenterX - 5, knobCenterY - 8, 10, 16);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, knobBorder, new Color(10, 14, 28, 255));

            // Сам бегунок (светлый, при перетаскивании — жёлтый)
            Rectangle knobInner = new(knobCenterX - 4, knobCenterY - 7, 8, 14);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, knobInner, _isDraggingSlider ? Color.Gold : Color.White);

            // 4. Поле ввода числа справа (скруглённое ванильное)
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
    }
}
