using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Settlements;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>
    /// Global map (design doc 25.9). At Planet and Region zoom it draws the contacts between settlements as
    /// great-circle lines coloured by relation (green good, yellow neutral, red bad), a ring of influence around
    /// every settlement in its banner colour, and an IMGUI legend (bottom-left) with population, technologies,
    /// contacts and trades. Lines come from a pool of LineRenderers lifted above the surface.
    /// </summary>
    public sealed class WorldMapOverlay : MonoBehaviour, IUiPanel
    {
        public bool Visible = true;
        public static bool ShowLinks48 = false;   // Stage 51: off by default for a clean planet view; toggleable in legend
        public float LiftAboveSurface = 4f;

        const int RingSegments = 48;
        const float RebuildInterval = 2.5f;   // Stage 68: was 1f (saves heavy SurfaceRadius scans every second!)
        const int MaxLegendRows = 14;
        static readonly Color GoodColor = new Color(0.30f, 0.90f, 0.35f);
        static readonly Color NeutralColor = new Color(0.98f, 0.85f, 0.25f);
        static readonly Color BadColor = new Color(0.95f, 0.25f, 0.20f);
        static readonly Color QuarrelColor = new Color(0.75f, 0.05f, 0.05f);
        static readonly Color DeadColor = new Color(0.5f, 0.5f, 0.5f);
        static readonly Color WarColor = new Color(1f, 0.05f, 0.45f);
        static readonly Color AllyColor = new Color(0.25f, 0.65f, 1f);

        sealed class PooledLine
        {
            public LineRenderer Renderer;
            public Color Color;
            public bool IsRing;
        }

        SettlementManager _settlements;
        PlanetCamera _camera;
        Transform _root;
        readonly List<PooledLine> _pool = new List<PooledLine>();
        readonly Dictionary<int, Vector3[]> _buffers = new Dictionary<int, Vector3[]>();
        int _used;
        float _rebuildTimer;
        Shader _lineShader;
        bool _shaderTried;
        Rect _legend;
        bool _legendShown;
        GUIStyle _cell, _cellSource;

        public void Init(SettlementManager settlements, PlanetCamera camera)
        {
            _settlements = settlements;
            _camera = camera;
            var go = new GameObject("WorldMapOverlay");
            go.transform.SetParent(transform, false);
            _root = go.transform;
            _rebuildTimer = 0f;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);

        public bool ContainsPointer(Vector2 p) => _legendShown && _legend.Contains(p);

        bool MapLevel => _camera != null && _camera.Level != ZoomLevel.Settlement;

        // ---------- lines ----------

        void LateUpdate()
        {
            if (_root == null || _settlements == null || _settlements.World == null) return;
            bool show = Visible && MapLevel;
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show) { _rebuildTimer = 0f; return; }
            _rebuildTimer -= Time.unscaledDeltaTime;
            if (_rebuildTimer <= 0f)
            {
                _rebuildTimer = RebuildInterval;
                Rebuild();
            }
            float width = Mathf.Clamp(_camera.Altitude * 0.0035f, 0.35f, 8f);
            for (int i = 0; i < _used; i++)
            {
                var line = _pool[i];
                if (line.Renderer != null) line.Renderer.widthMultiplier = line.IsRing ? width * 0.6f : width;
            }
        }

        readonly System.Collections.Generic.List<VillageLife.Settlements.SettlementData> _legendList40 = new System.Collections.Generic.List<VillageLife.Settlements.SettlementData>();

        void Rebuild()
        {
            var planet = _settlements.World;
            float radius = planet.Data.Radius;
            var list = _settlements.Settlements;
            _used = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                if (a == null || a.Erased) continue;   // Stage 40: an erased village has no ring and no lines

                // Stage 44: territory ring tightly encloses the actual furthest buildings of the settlement (neither too small nor giant!)
                if (a.Population > 0)
                {
                    float maxB = 14f;
                    if (a.Buildings != null)
                    {
                        for (int bi = 0; bi < a.Buildings.Count; bi++)
                        {
                            var b = a.Buildings[bi];
                            if (b == null || b.Burned) continue;
                            float bd = SphericalMath.ArcDistance(a.Center, b.Position, radius) + Buildings.BuildingCatalog.Footprint(b.Type) + 4f;
                            if (bd > maxB) maxB = bd;
                        }
                    }
                    float ring = Mathf.Max(maxB, Mathf.Clamp(15f + a.Population * 0.45f, 16f, 60f));
                    var pts = Buffer(RingSegments);
                    SphericalMath.TangentBasis(a.Center, out var t1, out var t2);
                    for (int k = 0; k < RingSegments; k++)
                    {
                        float ang = k * Mathf.PI * 2f / RingSegments;
                        pts[k] = Lifted(planet, SphericalMath.Rotate(a.Center, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), ring / radius));
                    }
                    var banner = a.Banner;
                    banner.a = 1f;
                    UseLine(pts, true, banner);
                }

                // Contacts (each pair once) — Stage 48: toggleable via ShowLinks48
                if (!ShowLinks48 || a.Contacts == null) continue;
                for (int c = 0; c < a.Contacts.Count; c++)
                {
                    if (a.Contacts[c] <= a.Id) continue;
                    var b = _settlements.GetSettlement(a.Contacts[c]);
                    if (b == null || b.Erased) continue;   // Stage 40 (also for old saves)
                    float angle = SphericalMath.AngleRad(a.Center, b.Center);
                    int segments = Mathf.Clamp(Mathf.CeilToInt(angle * radius / 8f), 12, 96);
                    var pts = Buffer(segments + 1);
                    for (int k = 0; k <= segments; k++)
                        pts[k] = Lifted(planet, SphericalMath.MoveTowards(a.Center, b.Center, angle * k / segments));
                    UseLine(pts, false, RelationColor(a, b));
                }
            }
            for (int i = _used; i < _pool.Count; i++)
                if (_pool[i].Renderer != null && _pool[i].Renderer.gameObject.activeSelf) _pool[i].Renderer.gameObject.SetActive(false);
        }

        Color RelationColor(SettlementData a, SettlementData b)
        {
            if (a.Population == 0 || b.Population == 0) return DeadColor;
            if (_settlements.AtWar(a, b)) return WarColor;
            if (_settlements.IsAllied(a, b)) return AllyColor;
            if (_settlements.IsQuarrelling(a, b)) return QuarrelColor;
            float r = _settlements.Relation(a, b);
            return r >= 20f ? GoodColor : r <= -20f ? BadColor : NeutralColor;
        }

        Vector3 Lifted(Planet planet, Vector3 dir) => planet.Center + dir * (planet.Data.SurfaceRadius(dir) + LiftAboveSurface);

        Vector3[] Buffer(int count)
        {
            if (!_buffers.TryGetValue(count, out var b)) { b = new Vector3[count]; _buffers[count] = b; }
            return b;
        }

        void UseLine(Vector3[] points, bool ring, Color color)
        {
            PooledLine line;
            if (_used < _pool.Count && _pool[_used].Renderer != null) line = _pool[_used];
            else
            {
                line = CreateLine(color);
                if (_used < _pool.Count) _pool[_used] = line; else _pool.Add(line);
            }
            _used++;
            var lr = line.Renderer;
            if (!lr.gameObject.activeSelf) lr.gameObject.SetActive(true);
            line.IsRing = ring;
            lr.loop = ring;
            lr.positionCount = points.Length;
            lr.SetPositions(points);
            if (line.Color != color)
            {
                line.Color = color;
                ApplyColor(lr, color);
            }
        }

        PooledLine CreateLine(Color color)
        {
            var go = new GameObject("MapLine");
            go.transform.SetParent(_root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = LightProbeUsage.Off;
            lr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 1;
            lr.widthMultiplier = 1f;
            lr.sharedMaterial = NewLineMaterial(color);
            var line = new PooledLine { Renderer = lr, Color = color };
            ApplyColor(lr, color);
            return line;
        }

        static void ApplyColor(LineRenderer lr, Color c)
        {
            lr.startColor = c;   // vertex-colour shaders (Sprites/Default)
            lr.endColor = c;
            var m = lr.sharedMaterial;
            if (m == null) return;
            bool vertexTint = m.shader != null && m.shader.name == "Sprites/Default"; // tinted by the vertex colour already
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", vertexTint ? Color.white : c);
        }

        /// <summary>One material per pooled line (bounded by the pool), so each line can carry its own colour.</summary>
        Material NewLineMaterial(Color c)
        {
            if (!_shaderTried)
            {
                _shaderTried = true;
                _lineShader = Shader.Find("Universal Render Pipeline/Unlit");
                if (_lineShader == null || !_lineShader.isSupported) _lineShader = Shader.Find("Sprites/Default");
                if (_lineShader != null && !_lineShader.isSupported) _lineShader = null;
            }
            Material m = _lineShader != null ? new Material(_lineShader) { name = "VL_MapLine" } : MaterialFactory.NewGlow(c, 1.2f);
            if (m == null) m = new Material(MaterialFactory.Get(c)) { name = "VL_MapLine_Lit" };
            return m;
        }

        void OnDestroy()
        {
            foreach (var line in _pool)
                if (line.Renderer != null && line.Renderer.sharedMaterial != null) Destroy(line.Renderer.sharedMaterial);
            _pool.Clear();
            if (_root != null) Destroy(_root.gameObject);
        }

        // ---------- legend ----------

        void OnGUI()
        {
            if (VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife) { _legend = Rect.zero; return; }
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            DrawBattleMarkers89();
            _legendShown = false;
            // Stage 84: Show the World Map Legend at ALL zoom levels (not only when zoomed far out), as long as enabled in Windows.
            if (!Visible || _settlements == null || UiPanels.IsHidden("map")) return;
            _legendList40.Clear();
            foreach (var st in _settlements.Settlements) if (st != null && !st.Erased) _legendList40.Add(st);   // Stage 40: erased villages are gone
            var list = _legendList40;
            if (list.Count == 0) return;
            UiStyles.Ensure();
            UiScale.Apply();
            if (_cell == null || _cellSource != UiStyles.Small)
            {
                _cellSource = UiStyles.Small;
                _cell = new GUIStyle(UiStyles.Small) { wordWrap = false, clipping = TextClipping.Clip };
            }

            int rows = Mathf.Min(list.Count, MaxLegendRows);
            bool more = list.Count > rows;
            float height = 60f + rows * 22f + (more ? 20f : 0f) + 28f;
            float h = UiScale.VirtualHeight;
            _legend = new Rect(12f, h - 44f - height, 352f, height);
            _legendShown = true;
            GUI.Box(_legend, GUIContent.none, UiStyles.Panel);
            if (UiPanels.CloseButton(_legend, "map")) return;
            float x = _legend.x + 12f, y = _legend.y + 8f;
            GUI.Label(new Rect(x, y, 160f, 24f), Loc.Tr("Карта світу"), UiStyles.Header);
            if (GUI.Button(new Rect(x + 172f, y, 124f, 22f), Loc.Tr(ShowLinks48 ? "Зв'язки: є" : "Зв'язки: ні"), ShowLinks48 ? UiStyles.ButtonActive : UiStyles.Button))
            {
                ShowLinks48 = !ShowLinks48;
                _rebuildTimer = 0f;
            }
            y += 28f;
            GUI.Label(new Rect(x, y, 130f, 20f), Loc.Tr("Поселення"), _cell);
            GUI.Label(new Rect(x + 136f, y, 48f, 20f), Loc.Tr("Люди"), _cell);
            GUI.Label(new Rect(x + 186f, y, 46f, 20f), Loc.Tr("Техн."), _cell);
            GUI.Label(new Rect(x + 234f, y, 48f, 20f), Loc.Tr("Конт."), _cell);
            GUI.Label(new Rect(x + 284f, y, 46f, 20f), Loc.Tr("Торг."), _cell);
            y += 24f;
            for (int i = 0; i < rows; i++)
            {
                var s = list[i];
                if (s == null) continue;
                UiStyles.Swatch(new Rect(x, y + 4f, 6f, 12f), s.Banner);
                if (GUI.Button(new Rect(x + 10f, y, 122f, 20f), Loc.Tr(s.Name), _cell) && _camera != null)
                    _camera.FocusOn(s.Center, _camera.SettlementAltitude);
                GUI.Label(new Rect(x + 136f, y, 48f, 20f), s.Population.ToString(), _cell);
                GUI.Label(new Rect(x + 186f, y, 46f, 20f), (s.Techs != null ? s.Techs.Count : 0).ToString(), _cell);
                GUI.Label(new Rect(x + 234f, y, 48f, 20f), _settlements.ContactCount(s).ToString(), _cell);
                GUI.Label(new Rect(x + 284f, y, 46f, 20f), s.TradesDone.ToString(), _cell);
                y += 22f;
            }
            if (more)
            {
                GUI.Label(new Rect(x, y, 324f, 20f), Loc.Tr("… і ще " + (list.Count - rows) + " поселень"), _cell);
                y += 20f;
            }
            y += 4f;
            UiStyles.Swatch(new Rect(x, y + 6f, 14f, 4f), GoodColor);
            GUI.Label(new Rect(x + 18f, y, 80f, 20f), Loc.Tr("дружба"), _cell);
            UiStyles.Swatch(new Rect(x + 104f, y + 6f, 14f, 4f), NeutralColor);
            GUI.Label(new Rect(x + 122f, y, 96f, 20f), Loc.Tr("нейтрально"), _cell);
            UiStyles.Swatch(new Rect(x + 224f, y + 6f, 14f, 4f), BadColor);
            GUI.Label(new Rect(x + 242f, y, 84f, 20f), Loc.Tr("ворожнеча"), _cell);
        }

        GUIStyle _battleBadge89;
        void DrawBattleMarkers89()
        {
            if (!Visible || _settlements == null || _camera == null || _camera.Cam == null) return;
            var cam = _camera.Cam;
            var planet = _settlements.World;
            if (planet == null || planet.Data == null) return;
            UiStyles.Ensure();
            if (_battleBadge89 == null)
            {
                _battleBadge89 = new GUIStyle(UiStyles.Small)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _battleBadge89.normal.textColor = new Color(1f, 0.92f, 0.72f);
            }

            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 6f);
            var list = _settlements.Settlements;
            float sf = UiScale.Factor;
            // Stage 90 (report 133502): ONLY show battle badge where an active Warband is actually fighting (Phase == 1), never permanently during peacetime/waiting!
            var bands = _settlements.Warbands;
            if (bands == null || bands.Count == 0) return;
            for (int i = 0; i < bands.Count; i++)
            {
                var wb = bands[i];
                if (wb == null || wb.Phase != 1 || wb.Members.Count == 0) continue;
                Vector3 midDir = wb.Position.normalized;
                if (midDir.sqrMagnitude < 0.01f) continue;
                Vector3 worldPt = planet.Center + midDir * (planet.Data.SurfaceRadius(midDir) + 8f);
                if (Vector3.Dot(midDir, (cam.transform.position - planet.Center).normalized) < 0.05f) continue;
                Vector3 sp = cam.WorldToScreenPoint(worldPt);
                if (sp.z <= 0f) continue;

                UiScale.Apply();
                float vx = sp.x / sf;
                float vy = (Screen.height - sp.y) / sf;
                float bw = 136f * pulse, bh = 24f;
                var r = new Rect(vx - bw * 0.5f, vy - bh * 0.5f, bw, bh);
                Color prev = GUI.color;
                GUI.color = new Color(0.85f, 0.12f, 0.16f, 0.92f);
                GUI.Box(r, GUIContent.none, UiStyles.Panel);
                GUI.color = prev;
                GUI.Label(r, Loc.T("[!] БИТВА", "[!] BATTLE"), _battleBadge89);
            }
        }
    }
}
