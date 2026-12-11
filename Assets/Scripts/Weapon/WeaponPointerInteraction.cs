using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace RackAndRun.Weapon
{
    /// <summary>État de la souris pour une frame, lu une seule fois puis passé à WeaponPointerInteraction.</summary>
    public struct WeaponPointerInput
    {
        public Vector2 Position;
        public bool PrimaryDown;
        public bool PrimaryHeld;
        public bool PrimaryUp;
        public bool SecondaryDown;

        public static WeaponPointerInput ReadMouse()
        {
            return new WeaponPointerInput
            {
                Position = WeaponMouse.Position,
                PrimaryDown = WeaponMouse.GetButtonDown(0),
                PrimaryHeld = WeaponMouse.GetButton(0),
                PrimaryUp = WeaponMouse.GetButtonUp(0),
                SecondaryDown = WeaponMouse.GetButtonDown(1)
            };
        }
    }

    /// <summary>
    /// Survol, sélection et manipulation à la souris des composants d'une arme (zones WeaponControlZone) vus par une caméra.
    /// Sert à la vitrine (caméra orbitale) comme à la zone d'arme de l'écran divisé (caméra fixe).
    /// Ne déplace jamais la caméra et ne touche à aucun HUD.
    /// </summary>
    public sealed class WeaponPointerInteraction
    {
        WeaponControlZone _hovered;
        WeaponControlZone _draggingZone;
        Vector2 _dragStartMouse;
        Vector2 _dragAxisScreen;
        float _dragMaxPx;
        bool _holdingTrigger;

        /// <summary>
        /// Faux : la détente n'est ni survolable ni cliquable. C'est le cas dans l'écran divisé, où l'on tire depuis
        /// la zone de jeu : un clic dans la zone de l'arme ne doit jamais déclencher un tir.
        /// </summary>
        public bool TriggerEnabled { get; set; } = true;

        public WeaponControlZone Hovered => _hovered;
        public WeaponControlZone Dragging => _draggingZone;
        public bool IsDragging => _draggingZone != null;
        public bool IsDraggingSlide => _draggingZone != null && _draggingZone.Kind == ControlKind.SlideDrag;

        /// <summary>
        /// À appeler une fois par frame. canHover est faux quand le pointeur ne doit pas commencer d'interaction
        /// (sur l'UI, hors de la zone de l'arme, caméra en rotation…). Une manipulation déjà commencée continue
        /// jusqu'au relâchement du bouton.
        /// </summary>
        public void Tick(RackRunWeapon weapon, Camera cam, in WeaponPointerInput input, bool canHover)
        {
            if (!weapon || !cam) return;
            Vector2 mousePos = input.Position;

            // Pendant qu'on tire la culasse (ou le levier d'armement), un clic droit la bloque ouverte sur l'arrêtoir.
            if (IsDraggingSlide && input.SecondaryDown)
                weapon.ToggleHoldOpenOrRelease();

            if (_draggingZone != null)
            {
                Vector2 delta = mousePos - _dragStartMouse;
                float distPx = delta.magnitude;
                if (distPx > _dragMaxPx) _dragMaxPx = distPx;

                if (input.PrimaryHeld)
                {
                    if (_draggingZone.Kind == ControlKind.SlideDrag)
                    {
                        float pxAlongBack = Vector2.Dot(delta, _dragAxisScreen);
                        float meters = weapon.PixelsToSlideMeters(cam, pxAlongBack);
                        weapon.UpdateSlideDrag(meters);
                    }
                    else if (_draggingZone.Kind == ControlKind.MagDrag)
                    {
                        float pxAlongUp = Vector2.Dot(delta, _dragAxisScreen);
                        float meters = weapon.PixelsToMagMeters(cam, pxAlongUp);
                        weapon.UpdateMagDrag(meters, weapon.ScreenDeltaToWeaponLocal(cam, delta));
                    }
                    else if (_draggingZone.Kind == ControlKind.LooseRoundDrag)
                    {
                        weapon.UpdateLooseRoundDrag(_draggingZone, weapon.ScreenDeltaToWeaponLocal(cam, delta));
                    }
                    else if (_draggingZone.Kind == ControlKind.JammedRoundDrag)
                    {
                        Vector3 localDelta = weapon.ScreenDeltaToWeaponLocal(cam, delta);
                        weapon.UpdateJammedRoundDrag(_draggingZone, localDelta);
                    }
                    else if (_draggingZone.Kind == ControlKind.Trigger)
                    {
                        weapon.SetTrigger(true);
                    }
                }
                if (input.PrimaryUp || !input.PrimaryHeld)
                {
                    bool quickClick = _dragMaxPx < 9f;
                    if (_draggingZone.Kind == ControlKind.SlideDrag)
                    {
                        weapon.EndSlideDrag();
                        if (quickClick) weapon.OnSlideQuickClick();
                    }
                    else if (_draggingZone.Kind == ControlKind.MagDrag)
                    {
                        weapon.EndMagDrag(quickClick);
                    }
                    else if (_draggingZone.Kind == ControlKind.JammedRoundDrag)
                    {
                        weapon.EndJammedRoundDrag(_draggingZone);
                    }
                    else if (_draggingZone.Kind == ControlKind.LooseRoundDrag)
                    {
                        weapon.EndLooseRoundDrag(_draggingZone);
                    }
                    else if (_draggingZone.Kind == ControlKind.Trigger)
                    {
                        weapon.SetTrigger(false);
                    }
                    _draggingZone = null;
                    _holdingTrigger = false;
                }
            }
            else if (canHover)
            {
                var pick = PickControl(weapon, cam, mousePos);
                SetHover(weapon, pick);

                if (input.PrimaryDown && pick != null && pick.IsInteractable)
                {
                    _dragStartMouse = mousePos;
                    _dragMaxPx = 0f;

                    if (pick.Kind == ControlKind.Trigger)
                    {
                        _draggingZone = pick;
                        _holdingTrigger = true;
                        weapon.SetTrigger(true);
                    }
                    else if (pick.Kind == ControlKind.SlideDrag)
                    {
                        _draggingZone = pick;
                        _dragAxisScreen = weapon.GetSlideAxisScreenDir(cam);
                        weapon.BeginSlideDrag();
                    }
                    else if (pick.Kind == ControlKind.MagDrag)
                    {
                        _draggingZone = pick;
                        _dragAxisScreen = weapon.GetMagUpAxisScreenDir(cam);
                        weapon.BeginMagDrag();
                    }
                    else if (pick.Kind == ControlKind.JammedRoundDrag)
                    {
                        _draggingZone = pick;
                        weapon.BeginJammedRoundDrag(pick);
                    }
                    else if (pick.Kind == ControlKind.LooseRoundDrag)
                    {
                        _draggingZone = pick;
                        weapon.BeginLooseRoundDrag(pick);
                    }
                    else
                    {
                        weapon.OnControlClick(pick);
                    }
                }
            }
            else
            {
                ClearHover(weapon);
            }

            if (_holdingTrigger && !input.PrimaryHeld)
            {
                _holdingTrigger = false;
                weapon.SetTrigger(false);
            }
        }

        /// <summary>Annule survol et manipulation en cours (changement d'arme, désactivation).</summary>
        public void Cancel(RackRunWeapon weapon)
        {
            if (weapon)
            {
                ClearHover(weapon);
                weapon.SetTrigger(false);
                weapon.EndSlideDrag();
                weapon.EndMagDrag(false);
                if (_draggingZone != null && _draggingZone.Kind == ControlKind.JammedRoundDrag)
                    weapon.EndJammedRoundDrag(_draggingZone);
                if (_draggingZone != null && _draggingZone.Kind == ControlKind.LooseRoundDrag)
                    weapon.EndLooseRoundDrag(_draggingZone);
            }
            _hovered = null;
            _draggingZone = null;
            _holdingTrigger = false;
        }

        /// <summary>Libellé du composant manipulé ou survolé (null si aucun).</summary>
        public string GetTooltip(RackRunWeapon weapon)
        {
            var activeZone = _draggingZone ?? _hovered;
            if (activeZone == null) return null;
            string tipText = activeZone.Label;
            if (IsDraggingSlide && (weapon is M16InteractiveWeapon || weapon is G17InteractiveWeapon))
                tipText += "   [Appui Clic D en arrière pour bloquer ouvert]";
            return tipText;
        }

        WeaponControlZone PickControl(RackRunWeapon weapon, Camera cam, Vector2 mousePos)
        {
            // D'abord les commandes cliquables à travers la carcasse (arrêtoir en surbrillance, cartouche coincée).
            WeaponControlZone bestThrough = null;
            float bestThroughScore = float.MaxValue;
            for (int i = 0; i < weapon.Controls.Count; i++)
            {
                var c = weapon.Controls[i];
                if (!c.ClickThroughReceiver || !c.IsInteractable) continue;
                if (!TriggerEnabled && c.Kind == ControlKind.Trigger) continue;
                if (TestControlScreenHit(weapon, cam, c, mousePos, out _, out float edgeDistPx, out _))
                {
                    float bias = c.PickPriorityBias + (c.Kind == ControlKind.JammedRoundDrag ? -8f : 0f);
                    float score = edgeDistPx + bias;
                    if (score < bestThroughScore)
                    {
                        bestThroughScore = score;
                        bestThrough = c;
                    }
                }
            }
            if (bestThrough != null) return bestThrough;

            // Puis les commandes ordinaires.
            WeaponControlZone best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < weapon.Controls.Count; i++)
            {
                var c = weapon.Controls[i];
                if (!c.IsInteractable) continue;
                if (!TriggerEnabled && c.Kind == ControlKind.Trigger) continue;
                if (!TestControlScreenHit(weapon, cam, c, mousePos, out float distPx, out _, out float depth)) continue;

                float priorityBias = c.PickPriorityBias
                    + (c.Kind == ControlKind.MagDrag ? 14f
                    : c.Kind == ControlKind.SlideDrag ? 10f
                    : 0f);
                float score = distPx + priorityBias + depth * 2f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }
            return best;
        }

        static bool TestControlScreenHit(RackRunWeapon weapon, Camera cam, WeaponControlZone c, Vector2 mousePos, out float distPx, out float edgeDistPx, out float depth)
        {
            distPx = float.MaxValue;
            edgeDistPx = float.MaxValue;
            depth = float.MaxValue;
            bool hit = false;

            for (int i = 0; i < c.Parts.Count; i++)
            {
                var t = c.Parts[i];
                if (!t || !t.gameObject.activeInHierarchy) continue;

                var direct = t.GetComponent<Renderer>();
                if (direct && direct.enabled)
                {
                    if (TestRendererHit(cam, direct, c.ScreenPickRadiusPx, mousePos, ref distPx, ref edgeDistPx, ref depth))
                        hit = true;
                }
                else
                {
                    var children = t.GetComponentsInChildren<Renderer>(false);
                    for (int k = 0; k < children.Length; k++)
                    {
                        var cr = children[k];
                        if (!cr || !cr.enabled || cr.name.EndsWith("_ThroughGlow")) continue;
                        if (TestRendererHit(cam, cr, c.ScreenPickRadiusPx, mousePos, ref distPx, ref edgeDistPx, ref depth))
                            hit = true;
                    }
                }
            }

            if (!hit && c.LocalFallbackCenter != Vector3.zero)
            {
                Vector3 wp = weapon.transform.TransformPoint(c.LocalFallbackCenter);
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z > 0.01f)
                {
                    float d = Vector2.Distance(mousePos, new Vector2(sp.x, sp.y));
                    if (d <= c.ScreenPickRadiusPx)
                    {
                        distPx = d;
                        edgeDistPx = d;
                        depth = sp.z;
                        hit = true;
                    }
                }
            }
            return hit;
        }

        static bool TestRendererHit(Camera cam, Renderer r, float pickRadiusPx, Vector2 mousePos, ref float distPx, ref float edgeDistPx, ref float depth)
        {
            if (!ProjectBoundsToScreenRect(cam, r.bounds, out Rect rect, out float minDepth)) return false;
            float pad = Mathf.Max(1f, pickRadiusPx * 0.35f);
            Rect padded = new Rect(rect.xMin - pad, rect.yMin - pad, rect.width + pad * 2f, rect.height + pad * 2f);
            if (!padded.Contains(mousePos)) return false;
            float d = Vector2.Distance(mousePos, rect.center);
            float dx = mousePos.x < rect.xMin ? rect.xMin - mousePos.x : (mousePos.x > rect.xMax ? mousePos.x - rect.xMax : 0f);
            float dy = mousePos.y < rect.yMin ? rect.yMin - mousePos.y : (mousePos.y > rect.yMax ? mousePos.y - rect.yMax : 0f);
            float ed = Mathf.Sqrt(dx * dx + dy * dy);
            if (ed < edgeDistPx) edgeDistPx = ed;
            if (d < distPx)
            {
                distPx = d;
                depth = minDepth;
                return true;
            }
            return false;
        }

        static bool ProjectBoundsToScreenRect(Camera cam, Bounds b, out Rect rect, out float minDepth)
        {
            Vector3 c = b.center;
            Vector3 e = b.extents;
            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;
            minDepth = float.MaxValue;
            bool anyInFront = false;

            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz);
                Vector3 sp = cam.WorldToScreenPoint(corner);
                if (sp.z <= 0.01f) continue;
                anyInFront = true;
                if (sp.x < minX) minX = sp.x;
                if (sp.x > maxX) maxX = sp.x;
                if (sp.y < minY) minY = sp.y;
                if (sp.y > maxY) maxY = sp.y;
                if (sp.z < minDepth) minDepth = sp.z;
            }

            if (!anyInFront)
            {
                rect = default;
                return false;
            }
            rect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }

        void SetHover(RackRunWeapon weapon, WeaponControlZone zone)
        {
            if (_hovered == zone) return;
            ClearHover(weapon);
            _hovered = zone;
            if (_hovered != null && weapon.Cutaway != null)
            {
                Color col = _hovered.Kind == ControlKind.JammedRoundDrag
                    ? new Color(1.0f, 0.35f, 0.15f, 0.90f)
                    : _hovered.ClickThroughReceiver
                        ? new Color(0.25f, 0.95f, 1.0f, 0.85f)
                        : new Color(1.0f, 0.78f, 0.25f, 0.55f);
                weapon.Cutaway.SetHoverHighlight(_hovered.Parts, col);
            }
        }

        void ClearHover(RackRunWeapon weapon)
        {
            if (_hovered != null && weapon && weapon.Cutaway != null)
                weapon.Cutaway.SetHoverHighlight(_hovered.Parts, Color.clear);
            _hovered = null;
        }
    }

    /// <summary>Pointeur de la zone de l'arme : souris, ou curseur virtuel et gâchettes de la manette.</summary>
    public static class WeaponMouse
    {
        // Souris, ou curseur virtuel quand la manette le pilote.
        public static Vector2 Position => RackAndRun.UI.GamepadCursor.Position;

        // Manette : RT fait le clic gauche, RB le clic droit (bloquer la culasse ouverte pendant qu'on la tire).
        // LT est pris par le changement de zone du curseur (GamepadCursor).
        static ButtonControl GamepadButton(int idx)
        {
            Gamepad pad = Gamepad.current;
            if (pad == null) return null;
            if (idx == 0) return pad.rightTrigger;
            if (idx == 1) return pad.rightShoulder;
            return null;
        }

        static ButtonControl MouseButton(int idx)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return null;
            if (idx == 0) return mouse.leftButton;
            if (idx == 1) return mouse.rightButton;
            if (idx == 2) return mouse.middleButton;
            return null;
        }

        // Souris et manette comptent comme un seul bouton : appuyé dès que l'un l'est, relâché quand plus aucun ne l'est.
        static bool HeldBefore(ButtonControl button)
        {
            return button != null && (button.isPressed || button.wasReleasedThisFrame) && !button.wasPressedThisFrame;
        }

        static bool Held(ButtonControl button) => button != null && button.isPressed;

        public static bool GetButtonDown(int idx)
        {
            ButtonControl mouse = MouseButton(idx);
            ButtonControl pad = GamepadButton(idx);
            bool before = HeldBefore(mouse) || HeldBefore(pad);
            return !before && (Held(mouse) || Held(pad));
        }

        public static bool GetButton(int idx)
        {
            return Held(MouseButton(idx)) || Held(GamepadButton(idx));
        }

        public static bool GetButtonUp(int idx)
        {
            ButtonControl mouse = MouseButton(idx);
            ButtonControl pad = GamepadButton(idx);
            bool before = HeldBefore(mouse) || HeldBefore(pad);
            return before && !Held(mouse) && !Held(pad);
        }

        public static float ScrollY
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                if (Mouse.current != null) return Mouse.current.scroll.ReadValue().y / 120f;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.mouseScrollDelta.y;
#else
                return 0f;
#endif
            }
        }
    }
}
