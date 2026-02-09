using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using PregnancyOddsExpanded.Integration;

namespace PregnancyOddsExpanded.Infrastructure;

internal sealed class ScrollStateManager
{
    private readonly Dictionary<string, int> _pageScrollPositions = new();
    private readonly Func<IManifest> _getManifest;
    private readonly Func<IGenericModConfigMenuApi?> _getGmcmApi;
    private readonly Action<string> _logDebug;

    private string? _pendingRestorePage;
    private int _pendingRestorePosition;
    private int _restoreTicksRemaining;
    private bool _isRestorePending;

    private const string MainPageKey = "";
    private const string QuestionsNpcKey = "questions_npc";
    private const string QuestionsPlayerKey = "questions_player";

    public string? LastOpenPage { get; set; }

    internal bool IsPoeGmcmMenuOpen()
    {
        var gmcm = _getGmcmApi();
        return gmcm != null
            && gmcm.TryGetCurrentMenu(out var mod, out _)
            && mod.UniqueID == _getManifest().UniqueID;
    }

    internal ScrollStateManager(
        Func<IManifest> getManifest,
        Func<IGenericModConfigMenuApi?> getGmcmApi,
        Func<bool> isDebugMode,
        Action<string>? logDebug = null)
    {
        _getManifest = getManifest;
        _getGmcmApi = getGmcmApi;
        Func<bool> isDebugMode1 = isDebugMode;
        Action<string> logger = logDebug ?? (_ => { });
        _logDebug = msg =>
        {
            if (isDebugMode1())
                logger(msg);
        };
    }

    internal void SaveScrollPosition(string? pageId)
    {
        if (!IsPoeGmcmMenuOpen())
            return;

        string key = pageId ?? MainPageKey;
        int position = GetCurrentScrollPosition();
        if (position >= 0)
            _pageScrollPositions[key] = position;
    }

    internal int GetSavedScrollPosition(string? pageId)
    {
        string key = pageId ?? MainPageKey;
        return _pageScrollPositions.TryGetValue(key, out int pos) ? pos : 0;
    }

    internal void ClearAll()
    {
        _pageScrollPositions.Clear();
        _pendingRestorePage = null;
        _isRestorePending = false;
    }

    internal void ScheduleRestore(string? pageId, int position, int delayTicks = 3)
    {
        if (position <= 0)
            return;

        _pendingRestorePage = pageId;
        _pendingRestorePosition = position;
        _restoreTicksRemaining = delayTicks;
        _isRestorePending = true;
    }

    internal void ScheduleRestoreFromSaved(string? pageId, int delayTicks = 3)
    {
        int saved = GetSavedScrollPosition(pageId);
        if (saved > 0)
            ScheduleRestore(pageId, saved, delayTicks);
    }

    internal bool ProcessTick()
    {
        if (!_isRestorePending)
            return false;

        if (--_restoreTicksRemaining > 0)
            return false;

        var gmcm = _getGmcmApi();
        if (gmcm != null)
        {
            try
            {
                if (gmcm.TryGetCurrentMenu(out var mod, out var currentPage) &&
                    mod.UniqueID == _getManifest().UniqueID)
                {
                    string targetKey = _pendingRestorePage ?? MainPageKey;
                    string currentKey = currentPage ?? MainPageKey;

                    if (currentKey != targetKey)
                    {
                        if (_restoreTicksRemaining < -30)
                            _isRestorePending = false;
                        return false;
                    }
                }
                else
                {
                    _isRestorePending = false;
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logDebug($"Menu check failed: {ex.Message}");
                _isRestorePending = false;
                return false;
            }
        }

        if (TryRestoreScrollPosition(_pendingRestorePosition))
        {
            _isRestorePending = false;
            return true;
        }

        if (_restoreTicksRemaining < -30)
            _isRestorePending = false;

        return false;
    }

    internal void TrackScrollPositionForCurrentPage(string? currentPage)
    {
        if (!IsPoeGmcmMenuOpen())
            return;

        if (currentPage == QuestionsNpcKey || currentPage == QuestionsPlayerKey)
        {
            int position = GetCurrentScrollPosition();
            if (position >= 0)
            {
                string key = currentPage;
                _pageScrollPositions[key] = position;
            }
        }
    }

    internal void OnPageChanged(string? oldPage, string? newPage)
    {
        if (string.IsNullOrEmpty(oldPage) && !string.IsNullOrEmpty(newPage))
            SaveScrollPosition(MainPageKey);

        LastOpenPage = newPage;
    }

    internal string? GetRedirectPage(string? currentPage, string? lastPage)
    {
        if (string.IsNullOrEmpty(currentPage) && !string.IsNullOrEmpty(lastPage))
        {
            if (lastPage.StartsWith("npc_q") && lastPage.EndsWith("_config"))
                return QuestionsNpcKey;
            if (lastPage.StartsWith("player_q") && lastPage.EndsWith("_config"))
                return QuestionsPlayerKey;
        }
        return null;
    }

    private int GetCurrentScrollPosition()
    {
        try
        {
            if (!IsPoeGmcmMenuOpen())
                return -1;
            var menu = FindActiveGmcmMenu();
            if (menu == null)
                return -1;

            var tableField = menu.GetType().GetField("Table", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
            var table = tableField?.GetValue(menu);
            if (table == null)
                return -1;

            var scrollbarProp = table.GetType().GetProperty("Scrollbar", BindingFlags.Public | BindingFlags.Instance);
            var scrollbar = scrollbarProp?.GetValue(table);
            if (scrollbar == null)
                return -1;

            var topRowProp = scrollbar.GetType().GetProperty("TopRow", BindingFlags.Public | BindingFlags.Instance);
            if (topRowProp != null)
                return (int)(topRowProp.GetValue(scrollbar) ?? 0);
        }
        catch (Exception ex)
        {
            _logDebug($"GetScrollPosition failed: {ex.Message}");
        }
        return -1;
    }

    private bool TryRestoreScrollPosition(int position)
    {
        if (position <= 0)
            return true;

        try
        {
            if (!IsPoeGmcmMenuOpen())
                return false;
            var menu = FindActiveGmcmMenu();
            if (menu == null)
                return false;

            var tableField = menu.GetType().GetField("Table", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
            var table = tableField?.GetValue(menu);
            if (table == null)
                return false;

            var scrollbarProp = table.GetType().GetProperty("Scrollbar", BindingFlags.Public | BindingFlags.Instance);
            var scrollbar = scrollbarProp?.GetValue(table);
            if (scrollbar == null)
                return false;

            var maxTopRowProp = scrollbar.GetType().GetProperty("MaxTopRow", BindingFlags.Public | BindingFlags.Instance);
            if (maxTopRowProp != null)
            {
                int maxTopRow = (int)(maxTopRowProp.GetValue(scrollbar) ?? 0);
                if (maxTopRow <= 0)
                    return false;
                position = Math.Min(position, maxTopRow);
            }

            var scrollToMethod = scrollbar.GetType().GetMethod("ScrollTo", BindingFlags.Public | BindingFlags.Instance);
            if (scrollToMethod != null)
            {
                scrollToMethod.Invoke(scrollbar, new object[] { position });
                return true;
            }
        }
        catch (Exception ex)
        {
            _logDebug($"RestoreScroll failed: {ex.Message}");
        }
        return false;
    }

    private IClickableMenu? FindActiveGmcmMenu()
    {
        try
        {
            var gmcm = _getGmcmApi();
            if (gmcm != null)
            {
                var gmcmAssembly = gmcm.GetType().Assembly;
                var gmcmModType = gmcmAssembly.GetType("GenericModConfigMenu.Mod");
                var activeMenuProp = gmcmModType?.GetProperty("ActiveConfigMenu", BindingFlags.Public | BindingFlags.Static);
                if (activeMenuProp != null)
                {
                    var menu = activeMenuProp.GetValue(null) as IClickableMenu;
                    if (menu != null) return menu;
                }
            }
        }
        catch (Exception ex)
        {
            _logDebug($"FindMenu failed: {ex.Message}");
        }

        IClickableMenu? root = Game1.activeClickableMenu;
        if (root == null) return null;

        if (root is TitleMenu)
            root = TitleMenu.subMenu;

        IClickableMenu? current = root;
        int safety = 0;
        while (current != null && safety++ < 10)
        {
            string typeName = current.GetType().FullName ?? "";
            if (typeName.Contains("GenericModConfigMenu") &&
                (typeName.Contains("SpecificModConfigMenu") || typeName.Contains("ModConfigMenu")))
                return current;

            var child = current.GetChildMenu();
            if (child == null) break;
            current = child;
        }

        return null;
    }
}

internal sealed class InteractiveTextBoxManager
{
    private readonly IModHelper _helper;
    private readonly Dictionary<string, TextBoxData> _textBoxes = new();
    private string? _activeTextBoxId = null;

    private static readonly char[] NewLineSeparator = new[] { '\n' };
    private static float? _cachedCharHeight;

    internal InteractiveTextBoxManager(IModHelper helper)
    {
        _helper = helper;

        helper.Events.Input.ButtonPressed += OnButtonPressed;
        helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
    }

    internal void RegisterTextBox(string fieldId, Func<string> getValue, Action<string> setValue,
        int width = 400, int height = 96)
    {
        var textBox = new TextBox(
            Game1.content.Load<Texture2D>("LooseSprites\\textBox"),
            null,
            Game1.smallFont,
            Game1.textColor
        )
        {
            Width = width,
            limitWidth = false
        };

        _textBoxes[fieldId] = new TextBoxData
        {
            TextBox = textBox,
            GetValue = getValue,
            SetValue = setValue,
            Width = width,
            Height = height,
            Bounds = Rectangle.Empty
        };
    }

    internal void ClearAll()
    {
        foreach (var data in _textBoxes.Values)
            data.TextBox.Selected = false;
        _textBoxes.Clear();
        _activeTextBoxId = null;
    }

    internal void SyncValue(string fieldId)
    {
        if (_textBoxes.TryGetValue(fieldId, out var data))
            data.TextBox.Text = data.GetValue() ?? "";
    }

    internal void SaveValue(string fieldId)
    {
        if (_textBoxes.TryGetValue(fieldId, out var data))
            data.SetValue(data.TextBox.Text);
    }

    internal void ResetValue(string fieldId)
    {
        if (_textBoxes.TryGetValue(fieldId, out var data))
            data.TextBox.Text = "";
    }

    internal void SaveAll()
    {
        foreach (var data in _textBoxes.Values)
            data.SetValue(data.TextBox.Text);
    }

    internal void Draw(string fieldId, SpriteBatch batch, Vector2 position)
    {
        if (!_textBoxes.TryGetValue(fieldId, out var data))
            return;

        var textBox = data.TextBox;

        textBox.X = (int)position.X;
        textBox.Y = (int)position.Y;
        data.Bounds = new Rectangle(textBox.X, textBox.Y, data.Width, data.Height);

        IClickableMenu.drawTextureBox(
            batch,
            Game1.menuTexture,
            new Rectangle(0, 256, 60, 60),
            textBox.X,
            textBox.Y,
            data.Width,
            data.Height,
            textBox.Selected ? Color.Wheat : Color.White,
            1f,
            false
        );

        string displayText = textBox.Text ?? "";
        string wrappedText = Game1.parseText(displayText, Game1.smallFont, data.Width - 32);
        batch.DrawString(
            Game1.smallFont,
            wrappedText,
            position + new Vector2(16, 12),
            Game1.textColor
        );

        if (textBox.Selected && Game1.currentGameTime.TotalGameTime.TotalMilliseconds % 1000 < 500)
        {
            var lines = wrappedText.Split(NewLineSeparator);
            float caretX = position.X + 16;
            float caretY = position.Y + 12;

            if (lines.Length > 0)
            {
                string lastLine = lines[^1];
                caretX += Game1.smallFont.MeasureString(lastLine).X + 2;
                caretY += (lines.Length - 1) * Game1.smallFont.LineSpacing;
            }

            _cachedCharHeight ??= Game1.smallFont.MeasureString("A").Y;

            batch.Draw(
                Game1.staminaRect,
                new Rectangle(
                    (int)caretX,
                    (int)caretY,
                    2,
                    (int)_cachedCharHeight.Value
                ),
                Game1.textColor
            );
        }
    }

    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (Game1.activeClickableMenu == null)
        {
            DeselectAll();
            return;
        }

        if (e.Button == SButton.Escape && _activeTextBoxId != null)
        {
            if (_textBoxes.TryGetValue(_activeTextBoxId, out var activeData) && activeData.TextBox.Selected)
            {
                activeData.TextBox.Selected = false;
                if (Game1.keyboardDispatcher.Subscriber == activeData.TextBox)
                    Game1.keyboardDispatcher.Subscriber = null;
                _activeTextBoxId = null;
                _helper.Input.Suppress(SButton.Escape);
                return;
            }
        }

        if (e.Button == SButton.MouseLeft)
        {
            int mouseX = Game1.getMouseX(true);
            int mouseY = Game1.getMouseY(true);

            bool clickedAnyTextBox = false;

            foreach (var kvp in _textBoxes)
            {
                var data = kvp.Value;
                if (data.Bounds.Width > 0 && data.Bounds.Height > 0 && data.Bounds.Contains(mouseX, mouseY))
                {
                    if (!data.TextBox.Selected)
                    {
                        if (_activeTextBoxId != null && _activeTextBoxId != kvp.Key)
                        {
                            if (_textBoxes.TryGetValue(_activeTextBoxId, out var prevData))
                                prevData.TextBox.Selected = false;
                        }

                        data.TextBox.Selected = true;
                        Game1.keyboardDispatcher.Subscriber = data.TextBox;
                    }
                    _activeTextBoxId = kvp.Key;
                    clickedAnyTextBox = true;
                    Game1.playSound("smallSelect");
                    break;
                }
            }

            if (!clickedAnyTextBox && _activeTextBoxId != null)
            {
                if (_textBoxes.TryGetValue(_activeTextBoxId, out var prevData) && prevData.TextBox.Selected)
                {
                    prevData.TextBox.Selected = false;
                    if (Game1.keyboardDispatcher.Subscriber == prevData.TextBox)
                        Game1.keyboardDispatcher.Subscriber = null;
                }
                _activeTextBoxId = null;
            }
        }
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (Game1.activeClickableMenu == null)
        {
            if (_activeTextBoxId != null)
                DeselectAll();
            return;
        }

        if (_activeTextBoxId != null && _textBoxes.TryGetValue(_activeTextBoxId, out var data))
        {
            if (data.TextBox.Selected && Game1.keyboardDispatcher.Subscriber != data.TextBox)
                Game1.keyboardDispatcher.Subscriber = data.TextBox;
        }
    }

    internal void DeselectAll()
    {
        foreach (var data in _textBoxes.Values)
        {
            if (data.TextBox.Selected)
            {
                data.TextBox.Selected = false;
                if (Game1.keyboardDispatcher.Subscriber == data.TextBox)
                    Game1.keyboardDispatcher.Subscriber = null;
            }
        }
        _activeTextBoxId = null;
    }

    internal void Dispose()
    {
        _helper.Events.Input.ButtonPressed -= OnButtonPressed;
        _helper.Events.GameLoop.UpdateTicked -= OnUpdateTicked;

        DeselectAll();
        _textBoxes.Clear();
    }

    private sealed class TextBoxData
    {
        public TextBox TextBox = null!;
        public Func<string> GetValue = null!;
        public Action<string> SetValue = null!;
        public int Width;
        public int Height;
        public Rectangle Bounds;
    }
}
