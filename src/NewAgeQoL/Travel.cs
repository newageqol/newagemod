using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace NewAgeQoL
{
    internal sealed class Spot
    {
        internal string Name;
        internal int Area;
        internal int[] Path;

        internal int Target => Path[Path.Length - 1];
    }

    internal sealed class Gate
    {
        internal int From, To, Vertex;
    }

    internal static class Travel
    {
        internal const string Moved = "сменилась локация";

        internal static string Status = "";
        internal static float StatusAt;

        private static Spot _running, _wanted;
        private static bool _abort, _ok;
        private static string _why;

        internal static bool Busy => _running != null;
        internal static bool IsRunning(Spot spot)
        {
            var now = _running;
            if (now == null || spot == null) return false;
            return ReferenceEquals(now, spot) || (now.Area == spot.Area && SamePath(now, spot));
        }

        internal static bool Enabled => false;

        private static int Town => Plugin.CfgTravelTown != null ? Plugin.CfgTravelTown.Value : 2;
        private static int Outer => Plugin.CfgTravelOuter != null ? Plugin.CfgTravelOuter.Value : 1002;

        private static string _rawSpots;
        private static List<Spot> _spots = new List<Spot>();

        internal static List<Spot> Spots()
        {
            string raw = Plugin.CfgTravelSpots != null ? Plugin.CfgTravelSpots.Value : "";
            if (raw == _rawSpots) return _spots;
            _rawSpots = raw;
            _spots = ParseSpots(raw);
            return _spots;
        }

        private static List<Spot> ParseSpots(string raw)
        {
            var list = new List<Spot>();
            if (string.IsNullOrEmpty(raw)) return list;
            foreach (var piece in raw.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = piece.LastIndexOf(':');
                if (colon <= 0) continue;

                string name = piece.Substring(0, colon).Trim();
                int area = 0;
                int at = name.LastIndexOf('@');
                if (at > 0 && int.TryParse(name.Substring(at + 1).Trim(), out int found))
                {
                    area = found;
                    name = name.Substring(0, at).Trim();
                }

                var path = new List<int>();
                foreach (var hop in piece.Substring(colon + 1).Split(new[] { '>' }, StringSplitOptions.RemoveEmptyEntries))
                    if (int.TryParse(hop.Trim(), out int vertex) && vertex >= 0) path.Add(vertex);

                if (name.Length == 0 || path.Count == 0) continue;
                list.Add(new Spot { Name = name, Area = area, Path = path.ToArray() });
            }
            return list;
        }

        private static readonly System.Reflection.FieldInfo PositionField = AccessTools.Field(typeof(GlobalMapController), "_currentPosition");

        internal static int Here()
        {
            try
            {
                var map = Gmc;
                if (map == null || !MapReady() || PositionField == null) return -1;
                return (int)PositionField.GetValue(map);
            }
            catch { return -1; }
        }

        internal static void AddHere()
        {
            int area = Area;
            int vertex = Here();
            if (area <= 0 || vertex < 0)
            {
                Notice.Show(Lang.T("Точку можно добавить только на карте мира — встань на нужную точку"), 4f);
                return;
            }
            foreach (var spot in Spots())
                if (spot.Area == area && spot.Target == vertex)
                {
                    Notice.Show(Lang.F("Эта точка уже есть в списке: «{0}»", spot.Name), 4f);
                    return;
                }
            TravelEdit.Ask(Lang.F("Новая точка: участок {0}, точка v{1}.\nКак её назвать?", area, vertex), "", name =>
            {
                var list = new List<Spot>(Spots());
                list.Add(new Spot { Name = name, Area = area, Path = new[] { vertex } });
                Save(list);
                Say(Lang.F("Точка «{0}» добавлена в список похода.", name));
                Plugin.Trace("[travel] added point '" + name + "' " + area + ":" + vertex);
            });
        }

        internal static void Rename(Spot spot)
        {
            if (spot == null) return;
            TravelEdit.Ask(Lang.F("Новое название для «{0}»", spot.Name), spot.Name, name =>
            {
                var list = new List<Spot>(Spots());
                int at = list.IndexOf(spot);
                if (at < 0) return;
                list[at] = new Spot { Name = name, Area = spot.Area, Path = spot.Path };
                Save(list);
                Plugin.Trace("[travel] point '" + spot.Name + "' renamed to '" + name + "'");
            });
        }

        internal static void Remove(Spot spot)
        {
            if (spot == null) return;
            TravelEdit.Confirm(Lang.F("Удалить точку «{0}» из списка похода?", spot.Name), Lang.T("Удалить"), () =>
            {
                var list = new List<Spot>(Spots());
                int at = list.FindIndex(one => ReferenceEquals(one, spot) || (one.Name == spot.Name && one.Area == spot.Area && SamePath(one, spot)));
                if (at < 0) return;
                if (IsRunning(list[at])) Cancel(Lang.T("точка удалена из списка"));
                list.RemoveAt(at);
                Save(list);
                Notice.Show(Lang.F("Точка «{0}» убрана из списка", spot.Name), 3f);
                Plugin.Trace("[travel] removed point '" + spot.Name + "'");
            });
        }

        internal static void Move(Spot spot, int to)
        {
            var list = new List<Spot>(Spots());
            int from = list.IndexOf(spot);
            if (from < 0) return;
            to = Mathf.Clamp(to, 0, list.Count - 1);
            if (to == from) return;
            list.RemoveAt(from);
            list.Insert(to, spot);
            Save(list);
            Plugin.Trace("[travel] point '" + spot.Name + "' moved to position " + (to + 1));
        }

        private static bool SamePath(Spot a, Spot b)
        {
            if (a.Path == null || b.Path == null || a.Path.Length != b.Path.Length) return false;
            for (int i = 0; i < a.Path.Length; i++)
                if (a.Path[i] != b.Path[i]) return false;
            return true;
        }

        private static void Save(List<Spot> list)
        {
            if (Plugin.CfgTravelSpots == null) return;
            var parts = new List<string>();
            foreach (var spot in list)
            {
                if (spot == null || spot.Path == null || spot.Path.Length == 0) continue;
                string name = spot.Name.Replace(",", " ").Replace(";", " ").Replace(":", " ").Replace("@", " ").Replace(">", " ").Trim();
                if (name.Length == 0) continue;
                var hops = new List<string>();
                foreach (int hop in spot.Path) hops.Add(hop.ToString());
                parts.Add(name + (spot.Area > 0 ? "@" + spot.Area : "") + ":" + string.Join(">", hops.ToArray()));
            }
            Plugin.CfgTravelSpots.Value = string.Join(", ", parts.ToArray());
        }

        private static string _rawGates;
        private static List<Gate> _gates = new List<Gate>();

        private static string SharedFile => System.IO.Path.Combine(System.IO.Path.Combine(BepInEx.Paths.CachePath, "NewAgeQoL"), "gates.txt");
        private static string _shared;

        private static string Shared()
        {
            if (_shared != null) return _shared;
            try { _shared = System.IO.File.Exists(SharedFile) ? System.IO.File.ReadAllText(SharedFile) : ""; }
            catch (Exception e) { Plugin.Caught("[travel] shared gates: " + e.Message); _shared = ""; }
            return _shared;
        }

        private static List<Gate> Gates()
        {
            var cfg = Plugin.CfgTravelGates;
            string raw = (cfg != null ? cfg.Value + "," + cfg.DefaultValue : "") + "," + Shared();
            if (raw == _rawGates) return _gates;
            _rawGates = raw;
            _gates = ParseGates(raw);
            return _gates;
        }

        private static List<Gate> ParseGates(string raw)
        {
            var list = new List<Gate>();
            if (string.IsNullOrEmpty(raw)) return list;
            foreach (var piece in raw.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int arrow = piece.IndexOf('>');
                int colon = piece.LastIndexOf(':');
                if (arrow <= 0 || colon <= arrow) continue;
                if (!int.TryParse(piece.Substring(0, arrow).Trim(), out int from)) continue;
                if (!int.TryParse(piece.Substring(arrow + 1, colon - arrow - 1).Trim(), out int to)) continue;
                if (!int.TryParse(piece.Substring(colon + 1).Trim(), out int vertex)) continue;
                if (from <= 0 || to <= 0 || vertex < 0) continue;
                if (list.Exists(one => one.From == from && one.To == to)) continue;
                list.Add(new Gate { From = from, To = to, Vertex = vertex });
            }
            return list;
        }

        private static bool IsArea(int id) => id >= 1000;

        private static List<Gate> Doors(int place) => Doors(LastMap, place);

        private static List<Gate> Doors(LocationMap map, int place)
        {
            var list = new List<Gate>();
            try
            {
                if (map == null || map.MapType != 0 || map.MapId != place || map.SceneObjects == null) return list;
                foreach (var one in map.SceneObjects)
                {
                    if (one == null || one.Id <= 0 || one.Id == place) continue;
                    if (one.ObjectType != EObjectType.LeaveTown && one.ObjectType != EObjectType.Link) continue;
                    list.Add(new Gate { From = place, To = one.Id, Vertex = 0 });
                }
            }
            catch (Exception e) { Plugin.Caught("[travel] location doors: " + e.Message); }
            return list;
        }

        private static bool Leads(LocationMap map, int from, int to)
        {
            if (map == null || map.MapType != 0 || map.MapId != from) return false;
            foreach (var gate in Doors(map, from))
                if (gate.To == to) return true;
            return false;
        }

        private static List<Gate> GateRoute(int from, int to)
        {
            if (from <= 0 || to <= 0) return null;
            if (from == to) return new List<Gate>();

            var all = new List<Gate>(Doors(from));
            all.AddRange(Gates());
            var seen = new HashSet<int> { from };
            var queue = new Queue<List<Gate>>();
            queue.Enqueue(new List<Gate>());
            while (queue.Count > 0)
            {
                var road = queue.Dequeue();
                int at = road.Count == 0 ? from : road[road.Count - 1].To;
                foreach (var gate in all)
                {
                    if (gate.From != at || seen.Contains(gate.To)) continue;
                    if (!Allowed(gate.From, gate.To)) continue;
                    if (at == from && IsArea(from) && !Passage(gate.Vertex)) continue;
                    var next = new List<Gate>(road) { gate };
                    if (gate.To == to) return next;
                    seen.Add(gate.To);
                    queue.Enqueue(next);
                }
            }
            return null;
        }

        internal static void Click(Spot spot)
        {
            if (spot == null || Plugin.Instance == null) return;
            if (Artifacts.Busy) { Say(Lang.T("Сейчас идёт работа с хранилищем — поход подождёт.")); return; }
            if (TownWalk.Busy) { Say(Lang.T("Сейчас идёт возврат в город — поход подождёт.")); return; }
            if (SideButtons.ClaimLocked()) { Plugin.Trace("[travel] travel is not allowed from a fight claim"); return; }
            _wanted = spot;
            Plugin.Instance.StartCoroutine(Switch(spot));
        }

        private static IEnumerator Switch(Spot spot)
        {
            if (Busy)
            {
                _abort = true;
                float t = 0f;
                while (_running != null && t < 5f) { yield return null; t += Time.unscaledDeltaTime; }
            }
            if (!ReferenceEquals(_wanted, spot)) yield break;
            yield return Run(spot);
        }

        private static IEnumerator Run(Spot spot)
        {
            _running = spot; _abort = false; AutoConfirm = false;
            Plugin.Trace("[travel] '" + spot.Name + "' started; " + Where());
            try
            {
                if (!Connected()) { Fail(Lang.T("нет соединения")); yield break; }

                if (spot.Area > 0)
                {
                    bool teleported = false;
                    for (int guard = 0; guard < 16 && Node() != spot.Area; guard++)
                    {
                        if (_abort) yield break;

                        int at = Node();
                        var road = at > 0 ? GateRoute(at, spot.Area) : null;
                        if (road == null || road.Count == 0)
                        {
                            if (at == Town || teleported)
                            {
                                Plugin.Trace("[travel] no road from " + at + " to area " + spot.Area);
                                RouteLog.Note("нет дороги " + at + ">" + spot.Area, "travel knows no road from " + at + " to area " + spot.Area + " ('" + spot.Name + "')");
                                Fail(Lang.T("не знаю дороги туда"));
                                yield break;
                            }
                            teleported = true;
                            yield return GoTown(spot, false);
                            if (!_ok) yield break;
                            continue;
                        }

                        Plugin.Trace("[travel] road " + Road(at, road));
                        yield return Hop(spot, road[0]);
                        if (!_ok) yield break;
                    }
                    if (Node() != spot.Area) { Fail(Lang.T("не добрался до места")); yield break; }

                    yield return Step(spot, spot.Target, false);
                    if (!_ok) yield break;
                }
                else
                {
                    if (!HasVertex(spot.Path[0]))
                    {
                        yield return GoTown(spot, true);
                        if (!_ok) yield break;
                    }
                    for (int i = 0; i < spot.Path.Length; i++)
                    {
                        yield return Step(spot, spot.Path[i], i < spot.Path.Length - 1);
                        if (!_ok) yield break;
                    }
                }

                Say(Lang.F("«{0}»: на месте.", spot.Name));
                Plugin.Trace("[travel] '" + spot.Name + "' reached; " + Where());
            }
            finally { _running = null; AutoConfirm = false; }
        }

        private static string Road(int from, List<Gate> road)
        {
            var text = new System.Text.StringBuilder(from.ToString());
            foreach (var gate in road) text.Append(" > ").Append(gate.To);
            return text.ToString();
        }

        private static int Node()
        {
            if (_mapType == 2) return MapReady() ? _area : -1;
            if (_mapType == 0) { int loc = Loc; return loc > 0 ? loc : -1; }
            return -1;
        }

        private static IEnumerator Hop(Spot spot, Gate gate)
        {
            if (IsArea(gate.From) && IsArea(gate.To)) yield return Step(spot, gate.Vertex, true, -1);
            else if (IsArea(gate.From)) yield return Step(spot, gate.Vertex, true, gate.To);
            else if (IsArea(gate.To)) yield return Leave(spot, gate.To);
            else yield return Door(spot, gate.To);
        }

        private static IEnumerator Door(Spot spot, int place)
        {
            Say(Lang.F("«{0}»: иду в локацию {1}…", spot.Name, place));
            Plugin.Trace("[travel] '" + spot.Name + "' → location " + place);
            int load = LoadStamp;
            if (!Send(new ChangeMapRequest(place))) { _ok = false; yield break; }
            yield return WaitFor(() => LoadStamp != load && Loc == place, 60f);
            if (!_ok) { Stop(Lang.F("не пустили в локацию {0}", place)); yield break; }
            yield return Settle();
            _ok = true;
        }

        private static IEnumerator Step(Spot spot, int vertex, bool enter) => Step(spot, vertex, enter, -1);

        private static IEnumerator Step(Spot spot, int vertex, bool enter, int place)
        {
            if (Locked(vertex))
            {
                Say(Lang.F("«{0}»: точка ещё не открыта.", spot.Name));
                Plugin.Trace("[travel] v" + vertex + " closed");
                RouteLog.Note("закрыта " + Area + ":" + vertex, "point v" + vertex + " in area " + Area + " is closed");
                _ok = false;
                yield break;
            }

            Say("«" + spot.Name + "»: " + (enter ? Lang.T("иду к переходу…") : Lang.T("иду…")));
            Plugin.Trace("[travel] '" + spot.Name + "' → v" + vertex + (enter ? " (gate)" : ""));
            AutoConfirm = enter;
            int arrived = ArrivedStamp, refused = RefusedStamp, load = LoadStamp;
            if (!Send(new BeginMoveRequest(vertex))) { _ok = false; yield break; }

            yield return WaitFor(() => ArrivedStamp != arrived || RefusedStamp != refused, 30f,
                                 () => LoadStamp != load);
            if (!_ok) { Stop(Lang.T("сервер не ответил на ход")); yield break; }

            if (RefusedStamp != refused)
            {
                if (RefusedAt != vertex)
                {
                    _ok = false;
                    Plugin.Trace("[travel] server does not lead to v" + vertex + ", standing at v" + RefusedAt);
                    if (Locked(vertex)) Say(Lang.F("«{0}»: точка ещё не открыта.", spot.Name));
                    else Stop(Blocked());
                    yield break;
                }
                if (enter && !Send(new GlobalMapActionRequest())) { _ok = false; yield break; }
            }

            if (!enter) { _ok = true; yield break; }

            Say(Lang.F("«{0}»: перехожу дальше…", spot.Name));
            if (place > 0) yield return WaitFor(() => LoadStamp != load && Loc == place, 120f);
            else yield return WaitFor(() => LoadStamp != load && MapReady(), 120f);
            if (!_ok) { Stop(place > 0 ? Lang.F("не вошёл в локацию {0}", place) : Lang.T("переход не открылся")); yield break; }
            AutoConfirm = false;
            yield return Settle();
            _ok = true;
        }

        private static bool Allowed(int place, int area)
        {
            int level = 0;
            try { var info = Ud?.UserInfo; level = info != null ? info.Level : 0; }
            catch (System.Exception slip) { Plugin.Slip("[Travel]", slip); }
            if (place == 2 && area == 1000 && level > 14) return false;
            if (place == 2 && area == 1002 && level > 0 && level < 6) return false;
            return true;
        }

        private static IEnumerator Leave(Spot spot, int area)
        {
            Say(Lang.F("«{0}»: выхожу на участок {1}…", spot.Name, area));
            int leave = LoadStamp;
            if (!Send(new LeaveTownRequest(area))) { _ok = false; yield break; }
            yield return WaitFor(() => LoadStamp != leave && MapReady(), 90f);
            if (!_ok)
            {
                RouteLog.Note("не выпустили " + Loc + ">" + area, "could not exit location " + Loc + " to area " + area);
                Stop(Lang.F("не вышел на участок {0}", area));
                yield break;
            }
            yield return Settle();
            _ok = true;
        }

        private static IEnumerator GoTown(Spot spot, bool outside)
        {
            if (!InTown())
            {
                Say(Lang.F("«{0}»: телепорт в город…", spot.Name));
                int load = LoadStamp;
                if (!Send(new ReturnToIlleniumRequest(true))) { _ok = false; yield break; }
                yield return WaitFor(() => LoadStamp != load && InTown(), 90f);
                if (!_ok) { Stop(Lang.T("не дождался города")); yield break; }
                yield return Settle();
            }
            if (!outside) { _ok = true; yield break; }

            Say(Lang.F("«{0}»: выхожу из города…", spot.Name));
            int leave = LoadStamp;
            if (!Send(new LeaveTownRequest(Outer))) { _ok = false; yield break; }
            yield return WaitFor(() => LoadStamp != leave && MapReady(), 90f);
            if (!_ok) { Stop(Lang.T("не дождался внешнего мира")); yield break; }
            yield return Settle();
            _ok = true;
        }

        private static IEnumerator Settle()
        {
            float t = 0f;
            while (t < 0.2f && !_abort) { yield return null; t += Time.unscaledDeltaTime; }
        }

        private static IEnumerator WaitFor(Func<bool> done, float timeout) => WaitFor(done, timeout, null);

        private static IEnumerator WaitFor(Func<bool> done, float timeout, Func<bool> giveUp)
        {
            _ok = false; _why = null;
            float t = 0f;
            while (true)
            {
                if (done()) { _ok = true; yield break; }
                if (giveUp != null && giveUp()) { _why = Moved; yield break; }
                if (_abort) { _why = Lang.T("остановлен вручную"); yield break; }
                if (InCombat()) { _why = Lang.T("начался бой"); yield break; }
                if (!Connected()) { _why = Lang.T("нет соединения"); yield break; }
                yield return null;
                t += Time.unscaledDeltaTime;
                if (t >= timeout) { _why = Lang.F("таймаут {0}с", Mathf.RoundToInt(timeout)); yield break; }
            }
        }

        private static IUserData Ud
        {
            get { try { return Controllers.User; } catch { return null; } }
        }

        private static int Loc { get { var user = Ud; return user != null ? user.CurrentLocationId : -1; } }

        internal static bool Connected()
        {
            try { return NetworkConnection.Instance != null && NetworkConnection.Instance.IsConnected(); }
            catch { return false; }
        }

        internal static bool InCombat() => SideButtons.InCombat();

        internal static bool InTown()
        {
            try { return Loc == Town && SceneWorkFlow.IsCurrentScene(EUnityScene.StaticLocation); }
            catch { return false; }
        }

        private static GlobalMapController Gmc
        {
            get { try { return Controllers.Get<GlobalMapController>(); } catch { return null; } }
        }

        internal static bool MapReady()
        {
            var map = Gmc;
            return map != null && map.Vertices != null && map.Vertices.Length > 0;
        }

        private static bool HasVertex(int id) => Vertex(id) != null;

        private static bool Passage(int id)
        {
            var vertex = Vertex(id);
            return vertex == null || vertex.VertexType == EGlobalMapVertexType.SavePoint;
        }

        private static GlobalMapVertex Vertex(int id)
        {
            var map = Gmc;
            var all = map != null ? map.Vertices : null;
            if (all == null) return null;
            foreach (var vertex in all)
                if (vertex != null && vertex.Id == id) return vertex;
            return null;
        }

        private static string Blocked()
        {
            var shut = Shut();
            if (shut.Count == 0) return Lang.T("сервер не пускает дальше");
            var list = new System.Text.StringBuilder();
            for (int i = 0; i < shut.Count && i < 5; i++)
            {
                if (list.Length > 0) list.Append(", ");
                list.Append(shut[i]);
            }
            if (shut.Count > 5) list.Append(Lang.T(" и ещё ")).Append(shut.Count - 5);
            return Lang.F("дорога закрыта: по пути не открыты точки {0}", list);
        }

        private static List<int> Shut()
        {
            var list = new List<int>();
            try
            {
                var map = Gmc;
                var all = map != null ? map.Vertices : null;
                if (all == null) return list;
                foreach (var vertex in all)
                    if (vertex != null && vertex.State == EGlobalMapVertexState.Closed) list.Add(vertex.Id);
                list.Sort();
            }
            catch (System.Exception slip) { Plugin.Slip("[Travel]", slip); }
            return list;
        }

        private static bool Locked(int id)
        {
            var vertex = Vertex(id);
            return vertex != null && vertex.State == EGlobalMapVertexState.Closed;
        }

        private static string Where()
        {
            var map = Gmc;
            return "area=" + Area + " loc=" + Loc
                 + " map=" + (map == null ? "none" : "vertices " + (map.Vertices != null ? map.Vertices.Length : -1));
        }

        private static bool Send(BaseRequest request)
        {
            try
            {
                var conn = NetworkConnection.Instance;
                if (conn == null || !conn.IsConnected()) { Fail(Lang.T("нет соединения")); return false; }
                conn.SendRequest(request);
                return true;
            }
            catch (Exception e)
            {
                Plugin.Fault("[travel] send: " + e.Message);
                Fail(Lang.F("ошибка отправки: {0}", e.Message));
                return false;
            }
        }

        internal static void Say(string text)
        {
            Status = text;
            StatusAt = Time.unscaledTime;
        }

        private static void Stop(string what)
        {
            if (_abort) return;
            if (_why == Moved)
            {
                Say(Lang.F("«{0}»: отменил — ты сменил локацию.", _running != null ? _running.Name : Lang.T("поход")));
                return;
            }
            Fail(what);
        }

        private static void Fail(string what)
        {
            string full = Lang.F("«{0}» прерван: {1}", _running != null ? _running.Name : Lang.T("поход"), what)
                        + (_why != null ? " (" + Lang.T(_why) + ")" : "");
            Plugin.Warn("[travel] " + full + "; " + Where());
            Say(full);
        }

        internal static int ArrivedStamp, LoadStamp, RefusedStamp;
        internal static int RefusedAt = -1;
        internal static bool AutoConfirm;
        private static int _area;

        internal static int Area => MapReady() ? _area : 0;

        internal static LocationMap LastMap;

        private static int _mapType = -1;
        private static int _seenArea = -1;
        private static int _seenVertex = -1;
        private static float _watchAt;
        private static int _viaArea = -1;
        private static int _viaVertex = -1;
        private static int _viaLocation = -1;
        private static int _lastPlace = -1;
        private static int _seenLid = -1;
        private static readonly List<Gate> _chain = new List<Gate>();

        internal static void Watch()
        {
            if (Time.unscaledTime < _watchAt) return;
            _watchAt = Time.unscaledTime + 0.25f;
            if (_mapType != 2 || !MapReady()) return;
            int vertex = Here();
            if (vertex < 0) return;
            _seenArea = _area;
            _seenVertex = vertex;
            var at = Vertex(vertex);
            _seenLid = at != null && at.VertexType == EGlobalMapVertexType.SavePoint ? at.LocationId : -1;
        }

        internal static void NotifyMap(LocationMap map)
        {
            if (map == null) return;
            var before = LastMap;
            LastMap = map;
            int area = map.RootLocation > 0 ? map.RootLocation : map.MapId;
            int type = map.MapType;
            if (type != 1)
            {
                if (type == 2)
                {
                    if (_mapType == 2 && _seenArea > 0 && area != _seenArea && _seenVertex >= 0 && _seenLid == area)
                        Learn(_seenArea, area, _seenVertex);
                    else if (_mapType == 0 && _viaArea > 0 && area != _viaArea && Leads(before, _lastPlace, area))
                    {
                        RouteLog.Note("через " + _viaArea + ":" + _viaVertex + ">" + _viaLocation + ">" + area,
                            "from area " + _viaArea + " (point v" + _viaVertex + ") through location " + _viaLocation + " reached area " + area);
                        Learn(_viaArea, _viaLocation, _viaVertex);
                        foreach (var link in _chain) Learn(link.From, link.To, 0);
                        Learn(_lastPlace, area, 0);
                    }
                    if (_mapType == 0 && _lastPlace > 0)
                        RouteLog.Note("выход " + _lastPlace + ">" + area, "exited location " + _lastPlace + " to area " + area);
                    Plugin.Trace("[travel] world map loaded, area " + area);
                    _viaArea = -1;
                    _chain.Clear();
                }
                else
                {
                    if (_mapType == 2 && _seenArea > 0 && _seenLid == map.MapId)
                    {
                        _chain.Clear();
                        _viaArea = _seenArea;
                        _viaVertex = _seenVertex;
                        _viaLocation = map.MapId;
                        Plugin.Trace("[travel] from area " + _seenArea + " at point v" + _seenVertex + " entered location " + map.MapId);
                    }
                    else if (_mapType == 0 && _lastPlace == map.MapId)
                    {
                        Plugin.Trace("[travel] location loaded again " + map.MapId);
                    }
                    else if (_mapType == 0 && _viaArea > 0 && _lastPlace > 0 && Leads(before, _lastPlace, map.MapId))
                    {
                        _chain.Add(new Gate { From = _lastPlace, To = map.MapId });
                        Plugin.Trace("[travel] location " + _lastPlace + " led to location " + map.MapId);
                    }
                    else
                    {
                        _viaArea = -1;
                        _chain.Clear();
                        Plugin.Trace("[travel] location loaded " + map.MapId);
                    }
                }
                _mapType = type;
                _lastPlace = type == 0 ? map.MapId : -1;
            }
            _area = area;
        }

        private static void Learn(int from, int to, int vertex)
        {
            foreach (var gate in Gates())
                if (gate.From == from && gate.To == to) return;
            string line = from + ">" + to + ":" + vertex;
            RouteLog.Note("переход " + line, "found a passage from " + from + " to " + to + (IsArea(from) ? " through point v" + vertex : ""));
            try
            {
                string shared = Shared().Trim();
                _shared = (shared.Length > 0 ? shared + ", " : "") + line;
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SharedFile));
                System.IO.File.WriteAllText(SharedFile, _shared);
            }
            catch (Exception e) { Plugin.Caught("[travel] shared gates not written: " + e.Message); }
            Plugin.Trace("[travel] remembered gate " + from + ">" + to + ":" + vertex);
        }

        internal static void NotifyRefused(int vertex) { RefusedAt = vertex; RefusedStamp++; }

        internal static void NotifyManualMove() => Cancel(Lang.T("идёшь по своему клику"));

        internal static void Cancel(string why)
        {
            if (_running == null) return;
            string name = _running.Name;
            _abort = true;
            _wanted = null;
            Say(Lang.F("«{0}»: отменил — {1}.", name, Lang.T(why)));
        }
    }

    [HarmonyPatch(typeof(LocationMapBuilder), "Build")]
    public static class TravelMapBuiltPatch
    {
        private static void Postfix(string locationXml, LocationMap __result)
        {
            Travel.NotifyMap(__result);
            MapDump.Save(locationXml, __result);
        }
    }

    [HarmonyPatch(typeof(GlobalMapController), "OnAction")]
    public static class TravelArrivedPatch
    {
        private static void Postfix() { Travel.ArrivedStamp++; }
    }

    [HarmonyPatch(typeof(GlobalMapController), "OnMoveTargetSelected")]
    public static class TravelManualMovePatch
    {
        private static void Prefix() { Travel.NotifyManualMove(); }
    }

    [HarmonyPatch(typeof(SceneLoader), "OnAssetsLoaded")]
    public static class TravelLoadedPatch
    {
        private static void Postfix() { Travel.LoadStamp++; }
    }

    [HarmonyPatch(typeof(GlobalMapController), "OnBeginMoveResponse")]
    public static class TravelMovePatch
    {
        private static void Prefix(object msg)
        {
            try
            {
                var steps = msg?.GetType().GetProperty("Transitions")?.GetValue(msg) as System.Collections.IEnumerable;
                if (steps == null) return;
                int count = 0, first = -1, last = -1;
                foreach (var step in steps)
                {
                    var ty = step.GetType();
                    int from = (int)ty.GetProperty("Source").GetValue(step);
                    int to = (int)ty.GetProperty("Target").GetValue(step);
                    if (first < 0) first = from;
                    last = to;
                    count++;
                }
                if (count == 1 && first == last) Travel.NotifyRefused(first);
            }
            catch (Exception e) { Plugin.Fault("[travel] move response: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(DialogFactory), "ShowConfirmMessageBox",
        new[] { typeof(string), typeof(Sprite), typeof(Action<EMessageBoxResult>), typeof(string), typeof(object[]) })]
    public static class TravelConfirmPatch
    {
        private const string ExitCaption = "messages.confirms.globalmap.exitcaption";
        private const string ExitMessage = "messages.confirms.globalmap.exit";

        private static bool Prefix(string caption, string message, Action<EMessageBoxResult> handler, ref ConfirmMessageBox __result)
        {
            if (!Travel.AutoConfirm) return true;
            if (caption != ExitCaption && message != ExitMessage) return true;

            Travel.AutoConfirm = false;
            __result = null;
            try { handler?.Invoke(EMessageBoxResult.MB_OK); }
            catch (Exception e) { Plugin.Fault("[travel] gate confirmation: " + e.Message); }
            return false;
        }
    }
}
