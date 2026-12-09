using RackAndRun.UI;
using RackRun.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Construit le menu de pause dans la scène ouverte : Canvas, fond assombri, panneau, boutons et fenêtre de
    /// confirmation, avec toutes les références du <see cref="PauseMenu"/> branchées. Relancer remplace l'ancien menu.
    /// </summary>
    /// <remarks>
    /// Aucun asset créé : police intégrée de Unity (LegacyRuntime), sprites par défaut des boutons Unity (UISprite),
    /// couleurs de l'interface de l'arme (<see cref="WeaponHudKit"/>) pour un style cohérent.
    /// Appelé aussi par DemoSceneBuilder, pour que les démos régénérées gardent leur menu.
    /// </remarks>
    public static class PauseMenuBuilder
    {
        public const string RootName = "PauseMenu";

        // Résolution de référence (cible du jeu) ; le Canvas Scaler adapte tout le reste.
        private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
        private const int CanvasSortingOrder = 200; // au-dessus de l'interface de l'arme (100)

        private const float PanelWidth = 560f;
        private const float ButtonHeight = 68f;
        private const int ButtonFontSize = 34;
        private const int TitleFontSize = 64;

        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.65f);
        private static readonly Color ConfirmDimColor = new Color(0f, 0f, 0f, 0.45f);
        // Bouton sélectionné (clavier, manette ou survol) : nettement plus clair que les autres pour se repérer d'un coup d'œil.
        private static readonly Color SelectedColor = new Color(0.13f, 0.47f, 0.58f, 1f);
        private static readonly Color PressedColor = new Color(0.07f, 0.26f, 0.34f, 1f);
        private static readonly Color DisabledColor = new Color(0.14f, 0.18f, 0.23f, 0.45f);

        private const float OptionsWidth = 820f;
        private const float InfoWidth = 940f;
        private const float RowHeight = 60f;
        private const float LabelWidth = 300f;
        private const float ValueWidth = 110f;
        private const int SliderSteps = 10; // un appui gauche / droite = 10 %

        private static Font _font;
        private static Sprite _buttonSprite;
        private static Sprite _backgroundSprite;
        private static Sprite _knobSprite;

        [MenuItem("Tools/Créer menu de pause")]
        private static void BuildFromMenu()
        {
            GameObject root = Build();
            Undo.RegisterCreatedObjectUndo(root, "Créer menu de pause");
            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log("[PauseMenu] Menu de pause créé dans la scène. Pense à enregistrer la scène.");
        }

        /// <summary>Crée le menu dans la scène active (en remplaçant un menu existant) et renvoie sa racine.</summary>
        public static GameObject Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _buttonSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            _backgroundSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            _knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            RemoveExisting();
            EnsureEventSystem();

            // Canvas plein écran, mis à l'échelle depuis 1920×1080.
            var root = new GameObject(RootName, typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CanvasSortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            // Contenu masqué quand le jeu tourne ; le fond assombri bloque les clics vers le jeu.
            RectTransform content = Stretch(new GameObject("Content", typeof(RectTransform)), root.transform);
            var group = content.gameObject.AddComponent<CanvasGroup>();
            AddImage(Stretch(new GameObject("Dim", typeof(RectTransform)), content), DimColor, null);

            RectTransform panel = CreatePanel("Panel", content, PanelWidth);
            CreateText("Title", panel, "PAUSE", TitleFontSize, WeaponHudKit.ColTextMain, 96f);

            // Premier bloc de boutons.
            RectTransform mainBlock = CreateBlock("MainBlock", panel);
            Button resume = CreateButton("ResumeButton", mainBlock, "Reprendre le jeu");
            Button restart = CreateButton("RestartButton", mainBlock, "Recommencer");
            Button options = CreateButton("OptionsButton", mainBlock, "Options");
            Button quit = CreateButton("QuitButton", mainBlock, "Quitter et sauvegarder");

            // Deuxième bloc, séparé du premier par un trait.
            CreateSeparator(panel);
            RectTransform secondBlock = CreateBlock("SecondBlock", panel);
            Button info = CreateButton("InfoButton", secondBlock, "Informations");
            Button map = CreateButton("MapButton", secondBlock, "Retour à la carte");

            SubMenuPanel optionsPanel = CreateOptionsPanel(content);
            SubMenuPanel infoPanel = CreateInfoPanel(content);
            ConfirmDialog confirm = CreateConfirmDialog(content);

            var menu = root.AddComponent<PauseMenu>();
            var so = new SerializedObject(menu);
            so.FindProperty("_content").objectReferenceValue = group;
            so.FindProperty("_panel").objectReferenceValue = panel;
            so.FindProperty("_confirmDialog").objectReferenceValue = confirm;
            so.FindProperty("_resumeButton").objectReferenceValue = resume;
            so.FindProperty("_restartButton").objectReferenceValue = restart;
            so.FindProperty("_optionsButton").objectReferenceValue = options;
            so.FindProperty("_quitButton").objectReferenceValue = quit;
            so.FindProperty("_optionsPanel").objectReferenceValue = optionsPanel;
            so.FindProperty("_infoButton").objectReferenceValue = info;
            so.FindProperty("_infoPanel").objectReferenceValue = infoPanel;
            so.FindProperty("_mapButton").objectReferenceValue = map;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Masqué par défaut dans la scène : PauseMenu l'affiche à l'ouverture.
            optionsPanel.gameObject.SetActive(false);
            infoPanel.gameObject.SetActive(false);
            confirm.gameObject.SetActive(false);
            content.gameObject.SetActive(false);
            return root;
        }

        private static void RemoveExisting()
        {
            foreach (PauseMenu existing in Object.FindObjectsByType<PauseMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }
        }

        // Navigation clavier / manette et clics : un EventSystem avec le module de l'Input System (l'ancien est interdit).
        private static void EnsureEventSystem()
        {
            EventSystem eventSystem = Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);
            if (eventSystem == null)
            {
                var go = new GameObject("EventSystem");
                Undo.RegisterCreatedObjectUndo(go, "Créer EventSystem");
                eventSystem = go.AddComponent<EventSystem>();
            }

            if (eventSystem.GetComponent<StandaloneInputModule>() is StandaloneInputModule legacy)
            {
                Undo.DestroyObjectImmediate(legacy);
            }

            if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
            {
                Undo.AddComponent<InputSystemUIInputModule>(eventSystem.gameObject);
            }
        }

        // Sous-menu Options : volume musique, volume effets, plein écran, Retour.
        private static SubMenuPanel CreateOptionsPanel(Transform parent)
        {
            RectTransform panel = CreatePanel("OptionsPanel", parent, OptionsWidth);
            CreateText("Title", panel, "OPTIONS", TitleFontSize, WeaponHudKit.ColTextMain, 96f);

            Slider music = CreateSliderRow("MusicRow", panel, "Volume musique", out Text musicValue);
            Slider sfx = CreateSliderRow("SfxRow", panel, "Volume effets", out Text sfxValue);
            Toggle fullscreen = CreateToggleRow("FullscreenRow", panel, "Plein écran");
            CreateSpacer(panel, 8f);
            Button back = CreateButton("BackButton", panel, "Retour");

            var subMenu = panel.gameObject.AddComponent<SubMenuPanel>();
            var so = new SerializedObject(subMenu);
            SerializedProperty selectables = so.FindProperty("_selectables");
            Selectable[] order = { music, sfx, fullscreen, back };
            selectables.arraySize = order.Length;
            for (int i = 0; i < order.Length; i++)
            {
                selectables.GetArrayElementAtIndex(i).objectReferenceValue = order[i];
            }

            so.FindProperty("_backButton").objectReferenceValue = back;
            so.ApplyModifiedPropertiesWithoutUndo();

            var options = panel.gameObject.AddComponent<OptionsPanel>();
            so = new SerializedObject(options);
            so.FindProperty("_musicSlider").objectReferenceValue = music;
            so.FindProperty("_musicValue").objectReferenceValue = musicValue;
            so.FindProperty("_sfxSlider").objectReferenceValue = sfx;
            so.FindProperty("_sfxValue").objectReferenceValue = sfxValue;
            so.FindProperty("_fullscreenToggle").objectReferenceValue = fullscreen;
            so.ApplyModifiedPropertiesWithoutUndo();
            return subMenu;
        }

        // Panneau Informations : contrôles sur deux colonnes (action / touche), version, Retour.
        private static SubMenuPanel CreateInfoPanel(Transform parent)
        {
            RectTransform panel = CreatePanel("InfoPanel", parent, InfoWidth);
            CreateText("Title", panel, "INFORMATIONS", TitleFontSize, WeaponHudKit.ColTextMain, 96f);
            CreateText("ControlsHeader", panel, "CONTRÔLES", 26, WeaponHudKit.ColTextAmber, 36f).alignment = TextAnchor.MiddleLeft;

            RectTransform columns = CreateRow("Controls", panel);
            Object.DestroyImmediate(columns.GetComponent<LayoutElement>());
            columns.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            Text actions = CreateText("Actions", columns, "", 28, WeaponHudKit.ColTextMain, -1f);
            actions.alignment = TextAnchor.UpperLeft;
            actions.fontStyle = FontStyle.Normal;
            actions.lineSpacing = 1.25f;
            actions.gameObject.AddComponent<LayoutElement>().preferredWidth = 400f;
            Text keys = CreateText("Keys", columns, "", 28, WeaponHudKit.ColTextCyan, -1f);
            keys.alignment = TextAnchor.UpperLeft;
            keys.lineSpacing = 1.25f;
            keys.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            CreateSeparator(panel);
            Text version = CreateText("Version", panel, "Version", 24, WeaponHudKit.ColTextSub, 32f);
            version.fontStyle = FontStyle.Normal;
            Button back = CreateButton("BackButton", panel, "Retour");

            var subMenu = panel.gameObject.AddComponent<SubMenuPanel>();
            var so = new SerializedObject(subMenu);
            SerializedProperty selectables = so.FindProperty("_selectables");
            selectables.arraySize = 1;
            selectables.GetArrayElementAtIndex(0).objectReferenceValue = back;
            so.FindProperty("_backButton").objectReferenceValue = back;
            so.ApplyModifiedPropertiesWithoutUndo();

            // La liste des contrôles garde ses valeurs par défaut (InfoPanel), modifiables dans l'Inspector.
            var info = panel.gameObject.AddComponent<InfoPanel>();
            so = new SerializedObject(info);
            so.FindProperty("_actionsColumn").objectReferenceValue = actions;
            so.FindProperty("_keysColumn").objectReferenceValue = keys;
            so.FindProperty("_versionText").objectReferenceValue = version;
            so.ApplyModifiedPropertiesWithoutUndo();
            info.Refresh();
            return subMenu;
        }

        // Trait horizontal entre deux blocs.
        private static void CreateSeparator(Transform parent)
        {
            var rect = new GameObject("Separator", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            AddImage(rect, WeaponHudKit.ColPanelBorder, null);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;
        }

        // Ligne « libellé | curseur | valeur ». Le curseur va de 0 à 10 par crans entiers.
        private static Slider CreateSliderRow(string name, Transform parent, string label, out Text value)
        {
            RectTransform row = CreateRow(name, parent);
            CreateRowLabel(row, label);

            var rect = new GameObject("Slider", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(row, false);
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            element.preferredHeight = 28f;

            Image background = AddImage(Stretch(new GameObject("Background", typeof(RectTransform)), rect), WeaponHudKit.ColBarBg, _backgroundSprite);
            ((RectTransform)background.transform).offsetMin = new Vector2(0f, 6f);
            ((RectTransform)background.transform).offsetMax = new Vector2(0f, -6f);

            RectTransform fillArea = Stretch(new GameObject("Fill Area", typeof(RectTransform)), rect);
            fillArea.offsetMin = new Vector2(4f, 6f);
            fillArea.offsetMax = new Vector2(-14f, -6f);
            var fill = new GameObject("Fill", typeof(RectTransform)).GetComponent<RectTransform>();
            fill.SetParent(fillArea, false);
            fill.sizeDelta = new Vector2(10f, 0f);
            AddImage(fill, SelectedColor, _buttonSprite);

            RectTransform handleArea = Stretch(new GameObject("Handle Slide Area", typeof(RectTransform)), rect);
            handleArea.offsetMin = new Vector2(14f, 0f);
            handleArea.offsetMax = new Vector2(-14f, 0f);
            var handle = new GameObject("Handle", typeof(RectTransform)).GetComponent<RectTransform>();
            handle.SetParent(handleArea, false);
            handle.sizeDelta = new Vector2(34f, 0f);
            Image knob = AddImage(handle, Color.white, _knobSprite);
            knob.type = Image.Type.Simple;

            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = knob;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = SliderSteps;
            slider.wholeNumbers = true;
            slider.value = SliderSteps;
            // Curseur sélectionné : bouton cyan vif (même code couleur que l'interface de l'arme).
            slider.colors = Tint(WeaponHudKit.ColTextSub, WeaponHudKit.ColTextCyan, Color.white);
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            rect.gameObject.AddComponent<SelectOnHover>();

            value = CreateText("Value", row, "100 %", 30, WeaponHudKit.ColTextSub, -1f);
            value.alignment = TextAnchor.MiddleRight;
            value.gameObject.AddComponent<LayoutElement>().preferredWidth = ValueWidth;
            return slider;
        }

        // Ligne « libellé | case à cocher ».
        private static Toggle CreateToggleRow(string name, Transform parent, string label)
        {
            RectTransform row = CreateRow(name, parent);
            CreateRowLabel(row, label);

            var rect = new GameObject("Toggle", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(row, false);
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = 48f;
            element.preferredHeight = 48f;
            Image box = AddImage(rect, Color.white, _buttonSprite);
            var check = new GameObject("Checkmark", typeof(RectTransform)).GetComponent<RectTransform>();
            Stretch(check.gameObject, rect);
            // Case cochée : carré plein cyan (le sprite Checkmark de Unity est gris foncé, illisible sur fond sombre).
            check.offsetMin = new Vector2(10f, 10f);
            check.offsetMax = new Vector2(-10f, -10f);
            Image checkmark = AddImage(check, WeaponHudKit.ColTextCyan, _buttonSprite);

            // Pousse la case vers la gauche de la ligne, alignée sous les curseurs.
            var filler = new GameObject("Filler", typeof(RectTransform));
            filler.transform.SetParent(row, false);
            filler.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var toggle = rect.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = checkmark;
            toggle.isOn = true;
            toggle.colors = Tint(WeaponHudKit.ColBtnIdle, SelectedColor, SelectedColor);
            toggle.navigation = new Navigation { mode = Navigation.Mode.None };
            rect.gameObject.AddComponent<SelectOnHover>();
            return toggle;
        }

        private static RectTransform CreateRow(string name, Transform parent)
        {
            var row = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(parent, false);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = RowHeight;
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 20f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return row;
        }

        private static void CreateRowLabel(Transform row, string label)
        {
            Text text = CreateText("Label", row, label, 30, WeaponHudKit.ColTextMain, -1f);
            text.alignment = TextAnchor.MiddleLeft;
            text.gameObject.AddComponent<LayoutElement>().preferredWidth = LabelWidth;
        }

        private static void CreateSpacer(Transform parent, float height)
        {
            var spacer = new GameObject("Spacer", typeof(RectTransform));
            spacer.transform.SetParent(parent, false);
            spacer.AddComponent<LayoutElement>().preferredHeight = height;
        }

        // Teintes d'un élément : repos ; survol et sélection identiques (le survol sélectionne) ; appui ; grisé.
        private static ColorBlock Tint(Color normal, Color selected, Color pressed)
        {
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = normal;
            colors.highlightedColor = selected;
            colors.selectedColor = selected;
            colors.pressedColor = pressed;
            colors.disabledColor = DisabledColor;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            return colors;
        }

        private static ConfirmDialog CreateConfirmDialog(Transform parent)
        {
            // Plein écran : son fond bloque les clics sur le menu derrière (fenêtre modale).
            RectTransform root = Stretch(new GameObject("ConfirmDialog", typeof(RectTransform)), parent);
            AddImage(root, ConfirmDimColor, null);

            RectTransform box = CreatePanel("Box", root, 900f);
            Text message = CreateText("Message", box, "Confirmer ?", 32, WeaponHudKit.ColTextMain, -1f);

            var row = new GameObject("Buttons", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(box, false);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 24f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            Button yes = CreateButton("YesButton", row, "Oui");
            Button no = CreateButton("NoButton", row, "Non");

            var dialog = root.gameObject.AddComponent<ConfirmDialog>();
            var so = new SerializedObject(dialog);
            so.FindProperty("_message").objectReferenceValue = message;
            so.FindProperty("_yesButton").objectReferenceValue = yes;
            so.FindProperty("_noButton").objectReferenceValue = no;
            so.ApplyModifiedPropertiesWithoutUndo();
            return dialog;
        }

        // Panneau centré dont la hauteur suit son contenu.
        private static RectTransform CreatePanel(string name, Transform parent, float width)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, 0f);
            AddImage(rect, WeaponHudKit.ColPanelBg, _buttonSprite);
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = WeaponHudKit.ColPanelBorder;
            outline.effectDistance = new Vector2(3f, -3f);

            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(40, 40, 32, 40);
            layout.spacing = 18f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = rect.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rect;
        }

        private static RectTransform CreateBlock(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rect;
        }

        private static Button CreateButton(string name, Transform parent, string label)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Image image = AddImage(rect, Color.white, _buttonSprite);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = ButtonHeight;

            // Teintes de l'interface de l'arme : repos ; survol et sélection identiques (le survol sélectionne) ; appui ; grisé.
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = Tint(WeaponHudKit.ColBtnIdle, SelectedColor, PressedColor);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            rect.gameObject.AddComponent<SelectOnHover>();

            Text text = CreateText("Label", rect, label, ButtonFontSize, WeaponHudKit.ColTextMain, -1f);
            Stretch(text.gameObject, rect);
            text.raycastTarget = false;
            return button;
        }

        // preferredHeight < 0 : hauteur du texte (lignes multiples).
        private static Text CreateText(string name, Transform parent, string value, int size, Color color, float preferredHeight)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = value;
            text.raycastTarget = false;
            if (preferredHeight > 0f)
            {
                rect.gameObject.AddComponent<LayoutElement>().preferredHeight = preferredHeight;
            }

            return text;
        }

        private static Image AddImage(RectTransform rect, Color color, Sprite sprite)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            return image;
        }

        private static RectTransform Stretch(GameObject go, Transform parent)
        {
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
