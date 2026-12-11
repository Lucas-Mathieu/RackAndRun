using System;
using System.Collections.Generic;
using System.Text;
using RackAndRun.Settings;
using RackAndRun.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;

namespace RackAndRun.Tutorial
{
    /// <summary>Morceau d'une instruction : texte simple, ou nom de touche à afficher dans un encadré.</summary>
    public readonly struct PromptSegment
    {
        public readonly string Text;
        public readonly bool IsKey;

        public PromptSegment(string text, bool isKey)
        {
            Text = text;
            IsKey = isKey;
        }
    }

    /// <summary>
    /// Noms affichables des touches, pour les instructions du tutoriel (et tout autre texte du jeu).
    /// Un texte contient des jetons entre accolades, remplacés par la touche réellement assignée :
    /// « Appuie sur {Jump} pour sauter » devient « Appuie sur Espace pour sauter », ou « Appuie sur A… » à la manette.
    ///
    /// Jetons connus : {MoveRight}, {MoveLeft}, {Up}, {Down}, {Jump}, {Crouch}, {Attack}, et {Skip} (passer la
    /// cinématique : Échap, la touche fixe de la pause, ou Menu à la manette).
    /// Toute autre action se nomme directement : {Player/Sprint}, ou {Player/Move:right} pour une partie de composite.
    ///
    /// Les touches suivent les touches redéfinies dans les options (mêmes bindings que KeyBindingRow) et la disposition
    /// du clavier (A physique = « Q » sur un AZERTY). Le dernier appareil utilisé décide clavier ou manette.
    /// <see cref="Changed"/> prévient quand un nom peut avoir changé : touche redéfinie ou changement d'appareil.
    /// </summary>
    public static class InputPromptResolver
    {
        // Jeton → action, partie de composite et binding d'origine au clavier (ou à la souris). Le binding d'origine est celui que les options
        // redéfinissent (KeyBindingRow._defaultPath) : l'instruction montre donc la touche que le joueur a pu changer.
        private readonly struct TokenTarget
        {
            public readonly string Action;
            public readonly string Part;
            public readonly string KeyboardDefault;
            // Touche fixe, hors des actions du projet (Échap de la pause) : chemin clavier et chemin manette.
            public readonly string FixedKeyboard;
            public readonly string FixedGamepad;

            public TokenTarget(string action, string part = null, string keyboardDefault = null)
            {
                Action = action;
                Part = part;
                KeyboardDefault = keyboardDefault;
                FixedKeyboard = null;
                FixedGamepad = null;
            }

            public TokenTarget(string fixedKeyboard, string fixedGamepad, bool isFixed)
            {
                Action = null;
                Part = null;
                KeyboardDefault = null;
                FixedKeyboard = fixedKeyboard;
                FixedGamepad = fixedGamepad;
            }
        }

        private static readonly Dictionary<string, TokenTarget> Tokens = new Dictionary<string, TokenTarget>(StringComparer.OrdinalIgnoreCase)
        {
            { "MoveRight", new TokenTarget("Player/Move", "right") },
            { "MoveLeft", new TokenTarget("Player/Move", "left") },
            { "Up", new TokenTarget("Player/Move", "up") },
            { "Down", new TokenTarget("Player/Move", "down") },
            { "Jump", new TokenTarget("Player/Jump") },
            { "Crouch", new TokenTarget("Player/Crouch", null, "<Keyboard>/shift") },
            // Même touche fixe que la pause (PauseMenu) : la pause est coupée pendant la cinématique.
            { "Skip", new TokenTarget("<Keyboard>/escape", "<Gamepad>/start", true) },
            { "Attack", new TokenTarget("Player/Attack", null, "<Mouse>/leftButton") },
            // Zone de l'arme : saisir une pièce (WeaponMouse), et passer le curseur d'une zone à l'autre à la manette.
            { "Interact", new TokenTarget("<Mouse>/leftButton", "<Gamepad>/rightTrigger", true) },
            { "SwitchZone", new TokenTarget("<Gamepad>/leftTrigger", "<Gamepad>/leftTrigger", true) },
            // Boutons fixes des fenêtres du tutoriel (passer le tutoriel) : Affichage, valider, retour.
            { "LockSlide", new TokenTarget("<Mouse>/rightButton", "<Gamepad>/rightShoulder", true) },
            { "View", new TokenTarget("<Gamepad>/select", "<Gamepad>/select", true) },
            { "Confirm", new TokenTarget("<Keyboard>/enter", "<Gamepad>/buttonSouth", true) },
            { "Back", new TokenTarget("<Keyboard>/escape", "<Gamepad>/buttonEast", true) },
        };

        // Noms français des touches du clavier, par nom de contrôle (dernier segment du chemin, en minuscules).
        // Les lettres et chiffres n'y sont pas : leur nom vient de la disposition du clavier.
        private static readonly Dictionary<string, string> KeyboardNames = new Dictionary<string, string>
        {
            { "space", "Espace" }, { "enter", "Entrée" }, { "numpadenter", "Entrée (pavé num.)" }, { "escape", "Échap" },
            { "tab", "Tab" }, { "backspace", "Retour arrière" }, { "capslock", "Verr. Maj" },
            { "shift", "Maj" }, { "leftshift", "Maj gauche" }, { "rightshift", "Maj droite" },
            { "ctrl", "Ctrl" }, { "leftctrl", "Ctrl gauche" }, { "rightctrl", "Ctrl droite" },
            { "alt", "Alt" }, { "leftalt", "Alt" }, { "rightalt", "Alt Gr" },
            { "leftmeta", "Windows" }, { "rightmeta", "Windows droite" }, { "contextmenu", "Menu" },
            { "leftarrow", "Flèche gauche" }, { "rightarrow", "Flèche droite" },
            { "uparrow", "Flèche haut" }, { "downarrow", "Flèche bas" },
            { "insert", "Inser" }, { "delete", "Suppr" }, { "home", "Début" }, { "end", "Fin" },
            { "pageup", "Page préc." }, { "pagedown", "Page suiv." },
            { "numlock", "Verr. Num" }, { "printscreen", "Impr. écran" }, { "scrolllock", "Arrêt défil." }, { "pause", "Pause" },
            { "numpaddivide", "/ (pavé num.)" }, { "numpadmultiply", "* (pavé num.)" }, { "numpadminus", "- (pavé num.)" },
            { "numpadplus", "+ (pavé num.)" }, { "numpadperiod", ". (pavé num.)" }, { "numpadequals", "= (pavé num.)" },
        };

        private static readonly Dictionary<string, string> MouseNames = new Dictionary<string, string>
        {
            { "leftbutton", "Clic gauche" }, { "rightbutton", "Clic droit" }, { "middlebutton", "Clic molette" },
            { "forwardbutton", "Bouton souris avant" }, { "backbutton", "Bouton souris arrière" },
        };

        // Manette générique : noms des boutons d'une manette Xbox, la plus répandue sur PC.
        private static readonly Dictionary<string, string> GamepadNames = new Dictionary<string, string>
        {
            { "buttonsouth", "A" }, { "buttoneast", "B" }, { "buttonwest", "X" }, { "buttonnorth", "Y" },
            { "leftshoulder", "LB" }, { "rightshoulder", "RB" }, { "lefttrigger", "LT" }, { "righttrigger", "RT" },
            { "start", "Menu" }, { "select", "Affichage" },
            { "leftstick", "Stick gauche" }, { "rightstick", "Stick droit" },
            { "leftstickpress", "Clic stick gauche" }, { "rightstickpress", "Clic stick droit" },
            { "dpad", "Croix directionnelle" }, { "up", "Croix haut" }, { "down", "Croix bas" },
            { "left", "Croix gauche" }, { "right", "Croix droite" },
        };

        // Manette PlayStation : mêmes boutons, symboles de la marque.
        private static readonly Dictionary<string, string> PlayStationNames = new Dictionary<string, string>
        {
            { "buttonsouth", "Croix" }, { "buttoneast", "Rond" }, { "buttonwest", "Carré" }, { "buttonnorth", "Triangle" },
            { "leftshoulder", "L1" }, { "rightshoulder", "R1" }, { "lefttrigger", "L2" }, { "righttrigger", "R2" },
            { "start", "Options" }, { "select", "Share" },
            { "leftstickpress", "L3" }, { "rightstickpress", "R3" },
        };

        // Direction d'un stick, quand une partie de composite (droite, gauche…) est lue sur un stick entier.
        private static readonly Dictionary<string, string> StickDirections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "right", "vers la droite" }, { "left", "vers la gauche" }, { "up", "vers le haut" }, { "down", "vers le bas" },
        };

        /// <summary>Vrai si le dernier appareil utilisé est une manette : les instructions montrent alors ses boutons.</summary>
        public static bool UsingGamepad { get; private set; }

        /// <summary>Un nom de touche peut avoir changé (touche redéfinie, passage clavier ↔ manette) : réafficher.</summary>
        public static event Action Changed;

        private static readonly StringBuilder Builder = new StringBuilder(128);
        private static readonly List<PromptSegment> Scratch = new List<PromptSegment>(8);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            UsingGamepad = false;
            Changed = null;
            InputSystem.onActionChange -= OnActionChange;
            GameSettings.Changed -= RaiseChanged;
            KeyBindingRow.Rebound -= RaiseChanged;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            InputSystem.onActionChange += OnActionChange;
            GameSettings.Changed += RaiseChanged;
            KeyBindingRow.Rebound += RaiseChanged;
        }

        private static void RaiseChanged()
        {
            Changed?.Invoke();
        }

        // Dernier appareil utilisé, d'après les actions du joueur et des menus qui se déclenchent.
        private static void OnActionChange(object obj, InputActionChange change)
        {
            if (change != InputActionChange.ActionPerformed || !(obj is InputAction action))
            {
                return;
            }

            InputDevice device = action.activeControl?.device;
            bool gamepad;
            if (device is Gamepad)
            {
                gamepad = true;
            }
            else if (device is Keyboard || device is Mouse)
            {
                gamepad = false;
            }
            else
            {
                return;
            }

            if (gamepad != UsingGamepad)
            {
                UsingGamepad = gamepad;
                RaiseChanged();
            }
        }

        /// <summary>Texte avec les jetons remplacés par les noms de touches, sans encadrés.</summary>
        public static string Resolve(string template)
        {
            Scratch.Clear();
            Parse(template, Scratch);
            Builder.Clear();
            foreach (PromptSegment segment in Scratch)
            {
                Builder.Append(segment.Text);
            }

            return Builder.ToString();
        }

        /// <summary>
        /// Découpe un texte en morceaux : le texte simple, et chaque jeton remplacé par le nom de sa touche (IsKey).
        /// Un jeton inconnu reste affiché tel quel, accolades comprises, pour se voir tout de suite en jeu.
        /// « {{ » et « }} » écrivent des accolades.
        /// </summary>
        public static void Parse(string template, List<PromptSegment> result)
        {
            if (string.IsNullOrEmpty(template))
            {
                return;
            }

            Builder.Clear();
            int i = 0;
            while (i < template.Length)
            {
                char c = template[i];
                if ((c == '{' || c == '}') && i + 1 < template.Length && template[i + 1] == c)
                {
                    Builder.Append(c);
                    i += 2;
                    continue;
                }

                int close = c == '{' ? template.IndexOf('}', i + 1) : -1;
                if (close < 0)
                {
                    Builder.Append(c);
                    i++;
                    continue;
                }

                string token = template.Substring(i + 1, close - i - 1);
                string key = KeyName(token);
                if (key == null)
                {
                    Builder.Append('{').Append(token).Append('}');
                }
                else
                {
                    if (Builder.Length > 0)
                    {
                        result.Add(new PromptSegment(Builder.ToString(), false));
                        Builder.Clear();
                    }

                    result.Add(new PromptSegment(key, true));
                }

                i = close + 1;
            }

            if (Builder.Length > 0)
            {
                result.Add(new PromptSegment(Builder.ToString(), false));
                Builder.Clear();
            }
        }

        /// <summary>Nom de la touche d'un jeton (« Jump », « Player/Move:right »…), null si le jeton est inconnu.</summary>
        public static string KeyName(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return null;
            }

            TokenTarget target;
            if (!Tokens.TryGetValue(token.Trim(), out target))
            {
                // Action nommée directement : « Map/Action » ou « Map/Action:partie ».
                if (token.IndexOf('/') < 0)
                {
                    return null;
                }

                int colon = token.IndexOf(':');
                target = colon < 0
                    ? new TokenTarget(token.Trim())
                    : new TokenTarget(token.Substring(0, colon).Trim(), token.Substring(colon + 1).Trim());
            }

            if (target.Action == null)
            {
                return FixedName(UsingGamepad ? target.FixedGamepad : target.FixedKeyboard);
            }

            InputAction action = InputSystem.actions != null ? InputSystem.actions.FindAction(target.Action) : null;
            if (action == null)
            {
                return null;
            }

            string name = UsingGamepad ? GamepadName(action, target.Part) : KeyboardName(action, target);
            // Rien pour l'appareil courant (action sans bouton manette, par exemple) : on essaie l'autre.
            if (string.IsNullOrEmpty(name))
            {
                name = UsingGamepad ? KeyboardName(action, target) : GamepadName(action, target.Part);
            }

            return string.IsNullOrEmpty(name) ? "?" : name;
        }

        private static string KeyboardName(InputAction action, TokenTarget target)
        {
            // Même binding que la ligne des options : la touche montrée est celle que le joueur a pu redéfinir.
            // Binding d'origine à la souris (tir) : la souris d'abord, le clavier ensuite.
            bool mouseFirst = target.KeyboardDefault != null && target.KeyboardDefault.StartsWith("<Mouse>");
            int index = mouseFirst
                ? FindBinding(action, target.Part, "<Mouse>")
                : KeyBindingRow.FindKeyboardBinding(action, target.Part, target.KeyboardDefault);
            if (index < 0 && mouseFirst)
            {
                index = KeyBindingRow.FindKeyboardBinding(action, target.Part, null);
            }

            if (index < 0)
            {
                index = FindBinding(action, target.Part, "<Mouse>");
            }

            if (index < 0)
            {
                return null;
            }

            string path = action.bindings[index].effectivePath;
            string control = LastSegment(path);
            if (path.StartsWith("<Mouse>"))
            {
                return MouseNames.TryGetValue(control, out string mouse) ? mouse : action.GetBindingDisplayString(index);
            }

            if (KeyboardNames.TryGetValue(control, out string french))
            {
                return french;
            }

            // Lettres, chiffres, ponctuation : le nom suit la disposition réelle du clavier (Q sur la touche A d'un AZERTY).
            if (Keyboard.current != null && InputControlPath.TryFindControl(Keyboard.current, path) is KeyControl key
                && !string.IsNullOrEmpty(key.displayName))
            {
                return key.displayName.ToUpperInvariant();
            }

            string display = action.GetBindingDisplayString(index);
            return string.IsNullOrEmpty(display) ? null : display.ToUpperInvariant();
        }

        private static string GamepadName(InputAction action, string part)
        {
            // Une partie de composite (droite…) peut être lue sur un stick entier : « Stick gauche vers la droite ».
            int index = FindBinding(action, part, "<Gamepad>");
            bool wholeStick = false;
            if (index < 0 && !string.IsNullOrEmpty(part))
            {
                index = FindBinding(action, null, "<Gamepad>");
                wholeStick = index >= 0;
            }

            if (index < 0)
            {
                return null;
            }

            string path = action.bindings[index].effectivePath;
            string control = LastSegment(path);
            string name = null;
            if (Gamepad.current is DualShockGamepad)
            {
                PlayStationNames.TryGetValue(control, out name);
            }

            if (name == null && !GamepadNames.TryGetValue(control, out name))
            {
                name = action.GetBindingDisplayString(index);
            }

            if (wholeStick && StickDirections.TryGetValue(part, out string direction))
            {
                name += " " + direction;
            }

            return name;
        }

        // Nom d'une touche fixe, d'après son chemin (« <Keyboard>/escape » → « Échap »).
        private static string FixedName(string path)
        {
            string control = LastSegment(path);
            Dictionary<string, string> table = path.StartsWith("<Gamepad>") ? GamepadNames
                : path.StartsWith("<Mouse>") ? MouseNames : KeyboardNames;
            if (path.StartsWith("<Gamepad>") && Gamepad.current is DualShockGamepad
                && PlayStationNames.TryGetValue(control, out string playStation))
            {
                return playStation;
            }

            return table.TryGetValue(control, out string name) ? name : control.ToUpperInvariant();
        }

        // Premier binding de l'appareil voulu (préfixe du chemin), pour la partie de composite donnée ou hors composite.
        private static int FindBinding(InputAction action, string part, string devicePrefix)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (binding.isComposite || !binding.effectivePath.StartsWith(devicePrefix))
                {
                    continue;
                }

                bool partMatches = string.IsNullOrEmpty(part)
                    ? !binding.isPartOfComposite
                    : binding.isPartOfComposite && string.Equals(binding.name, part, StringComparison.OrdinalIgnoreCase);
                if (partMatches)
                {
                    return i;
                }
            }

            return -1;
        }

        // « <Keyboard>/leftShift » → « leftshift » ; « <Gamepad>/dpad/right » → « right ».
        private static string LastSegment(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "";
            }

            int slash = path.LastIndexOf('/');
            return (slash >= 0 ? path.Substring(slash + 1) : path).ToLowerInvariant();
        }
    }
}
