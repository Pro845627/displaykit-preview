using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using DisplayKit.Elements;
using DisplayKit.Enums;
using DisplayKit.Interfaces;
using UnityEngine;
using UnityEngine.UIElements;

namespace DisplayKit.Preview
{
    /// <summary>
    /// Reads the real DisplayKit server-side canvas tree into the scene JSON understood by
    /// html/dk-render.js. Style values are read from DisplayKit's public style containers;
    /// only values that differ from the style default (StyleKeyword.Null) are emitted, so
    /// UI Toolkit inheritance continues to work in the renderer.
    /// </summary>
    internal sealed class SceneRecorder
    {
        private readonly List<string> _frames = new List<string>();
        private readonly Dictionary<int, string> _playerNames = new Dictionary<int, string>();
        private string _lastStateKey;

        public PreviewContext Context { get; set; }

        public int FrameCount => _frames.Count;

        /// <summary>Always records a frame, adding a Viewer player if the scenario has none.</summary>
        public void Capture(string label, float time)
        {
            if (Context.Players.Count == 0 && PreviewWorld.Players.Count == 0)
                Context.AddPlayer("Viewer");

            PreviewWorld.PrepareFrame();

            string playersJson, canvasesJson, stateKey;
            BuildWorldJson(out playersJson, out canvasesJson, out stateKey);
            AppendFrame(label, time, playersJson, canvasesJson);
            _lastStateKey = stateKey;
        }

        /// <summary>
        /// Records a frame only if the world state changed since the last frame. Used for the
        /// implicit "end" frame after a scenario that already called Frame().
        /// </summary>
        public bool CaptureIfChanged(string label, float time)
        {
            PreviewWorld.PrepareFrame();

            string playersJson, canvasesJson, stateKey;
            BuildWorldJson(out playersJson, out canvasesJson, out stateKey);
            if (_frames.Count > 0 && stateKey == _lastStateKey)
                return false;

            AppendFrame(label, time, playersJson, canvasesJson);
            _lastStateKey = stateKey;
            return true;
        }

        private void AppendFrame(string label, float time, string playersJson, string canvasesJson)
        {
            Json j = new Json();
            j.BeginObject();
            j.Prop("index", _frames.Count);
            j.Prop("label", label ?? $"frame {_frames.Count}");
            j.Prop("time", time);
            j.Key("players").Raw(playersJson);
            j.Key("canvases").Raw(canvasesJson);
            // The original stub counted property assignments. Here DisplayKit's real setters
            // run, but there is no supported hook to count assignments, so this is informational.
            j.Prop("writes", 0);
            j.EndObject();
            _frames.Add(j.ToString());
        }

        private void BuildWorldJson(out string playersJson, out string canvasesJson, out string stateKey)
        {
            Json players = new Json();
            players.BeginArray();
            foreach (PreviewPlayer player in PreviewWorld.Players)
            {
                _playerNames[player.ConnectionId] = player.Name;
                players.Value(player.ConnectionId);
            }
            players.EndArray();

            Json canvases = new Json();
            canvases.BeginArray();

            foreach (DisplayCanvas canvas in DisplayKitManager.ServerCanvases.Values.OrderBy(c => c.Id))
            {
                canvases.BeginObject();
                canvases.Prop("id", canvas.Id.Value);
                canvases.Key("sortOrder");
                if (canvas.SortOrder.HasValue) canvases.Value(canvas.SortOrder.Value); else canvases.Null();
                canvases.Prop("global", canvas.IsGloballySpawned);
                canvases.Prop("defaultVisibility", canvas.DefaultVisibility.ToString());

                canvases.Key("observers").BeginArray();
                foreach (KeyValuePair<int, ObserverStatus> observer in canvas.Observers.OrderBy(k => k.Key))
                {
                    canvases.BeginObject();
                    canvases.Prop("id", observer.Key);
                    canvases.Prop("visible", PreviewWorld.GetVisibility(canvas, observer.Key));
                    canvases.EndObject();
                }
                canvases.EndArray();

                canvases.Key("root");
                WriteElement(canvases, canvas, canvas, true);
                canvases.EndObject();
            }

            canvases.EndArray();

            playersJson = players.ToString();
            canvasesJson = canvases.ToString();
            stateKey = playersJson + "\n" + canvasesJson;
        }

        private static void WriteElement(Json j, DisplayCanvas canvas, IDisplayElement element, bool isRoot)
        {
            j.BeginObject();
            j.Prop("id", isRoot ? 0 : (element.Id ?? 0));
            j.Prop("type", element is DisplayCanvas ? "canvas" : element is DisplayText ? "text" : "element");

            if (element is DisplayText text)
                j.Prop("content", text.Content);

            j.Key("style").BeginObject();
            WriteStyle(j, element);
            j.EndObject();

            j.Key("children").BeginArray();
            foreach (IDisplayElement child in element.Children)
            {
                // Reading the live client-visible hierarchy: Remove() keeps the node in the
                // server-side Children list but removes it from IdToElement. Skip those nodes so
                // a removed element is not shown to existing viewers.
                if (!isRoot && child.Id.HasValue && !canvas.IdToElement.ContainsKey(child.Id.Value))
                    continue;
                WriteElement(j, canvas, child, false);
            }
            j.EndArray();

            j.EndObject();
        }

        private static void WriteStyle(Json j, IDisplayElement e)
        {
            WriteColor(j, "backgroundColor", e.Background.Color);

            WriteFloat(j, "flexGrow", e.Flex.Grow);
            WriteFloat(j, "flexShrink", e.Flex.Shrink);
            WriteLength(j, "flexBasis", e.Flex.Basis);
            WriteEnum(j, "flexDirection", e.Flex.Direction);
            WriteEnum(j, "flexWrap", e.Flex.Wrap);

            WriteEnum(j, "alignItems", e.Align.AlignItems);
            WriteEnum(j, "justifyContent", e.Align.JustifyContent);
            WriteEnum(j, "alignSelf", e.Align.AlignSelf);
            WriteEnum(j, "alignContent", e.Align.AlignContent);

            WriteLength(j, "width", e.Size.Width);
            WriteLength(j, "height", e.Size.Height);
            WriteLength(j, "minWidth", e.Size.MinWidth);
            WriteLength(j, "minHeight", e.Size.MinHeight);
            WriteLength(j, "maxWidth", e.Size.MaxWidth);
            WriteLength(j, "maxHeight", e.Size.MaxHeight);

            WriteLength(j, "marginTop", e.Spacing.MarginTop);
            WriteLength(j, "marginBottom", e.Spacing.MarginBottom);
            WriteLength(j, "marginLeft", e.Spacing.MarginLeft);
            WriteLength(j, "marginRight", e.Spacing.MarginRight);
            WriteLength(j, "paddingTop", e.Spacing.PaddingTop);
            WriteLength(j, "paddingBottom", e.Spacing.PaddingBottom);
            WriteLength(j, "paddingLeft", e.Spacing.PaddingLeft);
            WriteLength(j, "paddingRight", e.Spacing.PaddingRight);

            WriteColor(j, "borderTopColor", e.Border.TopColor);
            WriteColor(j, "borderBottomColor", e.Border.BottomColor);
            WriteColor(j, "borderLeftColor", e.Border.LeftColor);
            WriteColor(j, "borderRightColor", e.Border.RightColor);
            WriteFloat(j, "borderTopWidth", e.Border.TopWidth);
            WriteFloat(j, "borderBottomWidth", e.Border.BottomWidth);
            WriteFloat(j, "borderLeftWidth", e.Border.LeftWidth);
            WriteFloat(j, "borderRightWidth", e.Border.RightWidth);
            WriteLength(j, "borderTopLeftRadius", e.Border.TopLeftRadius);
            WriteLength(j, "borderTopRightRadius", e.Border.TopRightRadius);
            WriteLength(j, "borderBottomLeftRadius", e.Border.BottomLeftRadius);
            WriteLength(j, "borderBottomRightRadius", e.Border.BottomRightRadius);

            WriteEnum(j, "position", e.Position.Position);
            WriteLength(j, "top", e.Position.Top);
            WriteLength(j, "bottom", e.Position.Bottom);
            WriteLength(j, "left", e.Position.Left);
            WriteLength(j, "right", e.Position.Right);

            WriteTranslate(j, "translate", e.Transform.Translate);
            WriteScale(j, "scale", e.Transform.Scale);
            WriteRotate(j, "rotate", e.Transform.Rotate);
            WriteTransformOrigin(j, "transformOrigin", e.Transform.TransformOrigin);

            WriteEnum(j, "display", e.Display.Display);
            WriteEnum(j, "visibility", e.Display.Visibility);
            WriteFloat(j, "opacity", e.Display.Opacity);
            WriteEnum(j, "overflow", e.Display.Overflow);

            // Text properties apply to every element and inherit in UI Toolkit. Emit each one
            // only if it was given a non-default value. Font is special: in DisplayKit it is a
            // plain enum rather than a StyleEnum, so use the element's style-group state to
            // decide whether the real construct message would carry its default.
            if (e.Text.Font != DisplayKit.Enums.FontType.Default || e.IsNotNull(ElementStyleBits.Text))
                j.Prop("font", e.Text.Font.ToString());
            WriteEnum(j, "unityFontStyleAndWeight", e.Text.FontStyle);
            WriteEnum(j, "unityTextAlign", e.Text.Align);
            WriteEnum(j, "whiteSpace", e.Text.Wrap);
            WriteEnum(j, "textOverflow", e.Text.Overflow);
            WriteLength(j, "fontSize", e.Text.FontSize);
            WriteLength(j, "letterSpacing", e.Text.LetterSpacing);
            WriteLength(j, "wordSpacing", e.Text.WordSpacing);
            WriteLength(j, "unityParagraphSpacing", e.Text.ParagraphSpacing);
            WriteFloat(j, "unityTextOutlineWidth", e.Text.OutlineWidth);
            WriteColor(j, "color", e.Text.Color);
            WriteColor(j, "unityTextOutlineColor", e.Text.OutlineColor);
            WriteTextShadow(j, "textShadow", e.Text.TextShadow);
        }

        private static class ElementStyleBits
        {
            public const ulong Text = 512UL;
        }

        private static void WriteColor(Json j, string key, StyleColor value)
        {
            if (value.keyword == StyleKeyword.Null) return;
            j.Key(key);
            string keyword = Keyword(value.keyword);
            if (keyword != null)
            {
                j.Value(keyword);
                return;
            }
            WriteColorValue(j, value.value);
        }

        private static void WriteColorValue(Json j, Color color)
        {
            j.BeginArray().Value(color.r).Value(color.g).Value(color.b).Value(color.a).EndArray();
        }

        private static void WriteFloat(Json j, string key, StyleFloat value)
        {
            if (value.keyword == StyleKeyword.Null) return;
            j.Key(key);
            string keyword = Keyword(value.keyword);
            if (keyword != null) j.Value(keyword); else j.Value(value.value);
        }

        private static void WriteLength(Json j, string key, StyleLength value)
        {
            if (value.keyword == StyleKeyword.Null) return;
            j.Key(key);
            string keyword = Keyword(value.keyword);
            if (keyword != null)
            {
                j.Value(keyword);
                return;
            }
            j.Value(LengthText(value.value));
        }

        private static void WriteEnum<T>(Json j, string key, StyleEnum<T> value) where T : struct, IConvertible
        {
            if (value.keyword == StyleKeyword.Null) return;
            j.Key(key);
            string keyword = Keyword(value.keyword);
            if (keyword != null)
                j.Value(keyword);
            else
                j.Value(value.value.ToString());
        }

        private static void WriteTextShadow(Json j, string key, StyleTextShadow value)
        {
            if (value.keyword == StyleKeyword.Null) return;
            j.Key(key);
            string keyword = Keyword(value.keyword);
            if (keyword != null) { j.Value(keyword); return; }

            j.BeginObject();
            j.Key("offset").BeginArray().Value(value.value.offset.x).Value(value.value.offset.y).EndArray();
            j.Prop("blur", value.value.blurRadius);
            j.Key("color"); WriteColorValue(j, value.value.color);
            j.EndObject();
        }

        private static void WriteTranslate(Json j, string key, StyleTranslate value)
        {
            if (value.keyword == StyleKeyword.Null) return;
            j.Key(key);
            string keyword = Keyword(value.keyword);
            if (keyword != null) { j.Value(keyword); return; }

            j.BeginObject();
            j.Prop("x", LengthText(value.value.x));
            j.Prop("y", LengthText(value.value.y));
            j.Prop("z", value.value.z);
            j.EndObject();
        }

        private static void WriteScale(Json j, string key, StyleScale value)
        {
            if (value.keyword == StyleKeyword.Null) return;
            j.Key(key);
            string keyword = Keyword(value.keyword);
            if (keyword != null) { j.Value(keyword); return; }

            j.BeginArray().Value(value.value.value.x).Value(value.value.value.y).Value(value.value.value.z).EndArray();
        }

        private static void WriteRotate(Json j, string key, StyleRotate value)
        {
            if (value.keyword == StyleKeyword.Null) return;
            j.Key(key);
            string keyword = Keyword(value.keyword);
            if (keyword != null) { j.Value(keyword); return; }

            j.BeginObject().Prop("angle", value.value.angle.ToDegrees()).EndObject();
        }

        private static void WriteTransformOrigin(Json j, string key, StyleTransformOrigin value)
        {
            if (value.keyword == StyleKeyword.Null) return;
            j.Key(key);
            string keyword = Keyword(value.keyword);
            if (keyword != null) { j.Value(keyword); return; }

            j.BeginObject();
            j.Prop("x", LengthText(value.value.x));
            j.Prop("y", LengthText(value.value.y));
            j.Prop("z", value.value.z);
            j.EndObject();
        }

        private static string Keyword(StyleKeyword keyword)
        {
            switch (keyword)
            {
                case StyleKeyword.Auto: return "auto";
                case StyleKeyword.None: return "none";
                case StyleKeyword.Initial: return "initial";
                default: return null;
            }
        }

        private static string LengthText(Length length)
        {
            if (length.IsAuto()) return "auto";
            if (length.IsNone()) return "none";
            string value = length.value.ToString("0.###", CultureInfo.InvariantCulture);
            return length.unit == LengthUnit.Percent ? value + "%" : value + "px";
        }

        public string Build(string scenario, string description, string sourceAssembly, string error)
        {
            Json j = new Json();
            j.BeginObject();
            j.Prop("format", "displaykit-preview/1");
            j.Prop("scenario", scenario);
            j.Prop("description", description);
            j.Prop("assembly", sourceAssembly);
            j.Prop("generatedAt", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
            j.Prop("source", "Northwood.SCPSL " + typeof(DisplayCanvas).Assembly.GetName().Version);
            j.Key("error");
            if (error != null) j.Value(error); else j.Null();
            j.Key("playerNames").BeginObject();
            foreach (KeyValuePair<int, string> kv in _playerNames.OrderBy(k => k.Key))
                j.Prop(kv.Key.ToString(CultureInfo.InvariantCulture), kv.Value);
            j.EndObject();
            j.Key("frames").Raw("[\n" + string.Join(",\n", _frames) + "\n]");
            j.EndObject();
            return j.ToString();
        }
    }

    /// <summary>Minimal JSON writer (no package dependency in the runner).</summary>
    internal sealed class Json
    {
        private readonly StringBuilder _sb = new StringBuilder();
        private readonly Stack<bool> _first = new Stack<bool>();
        private bool _afterKey;

        public Json BeginObject() { Sep(); _sb.Append('{'); _first.Push(true); return this; }
        public Json EndObject() { _sb.Append('}'); _first.Pop(); return this; }
        public Json BeginArray() { Sep(); _sb.Append('['); _first.Push(true); return this; }
        public Json EndArray() { _sb.Append(']'); _first.Pop(); return this; }

        public Json Key(string key)
        {
            Sep();
            WriteString(key);
            _sb.Append(':');
            _afterKey = true;
            return this;
        }

        public Json Value(string s) { Sep(); if (s == null) _sb.Append("null"); else WriteString(s); return this; }
        public Json Value(int v) { Sep(); _sb.Append(v.ToString(CultureInfo.InvariantCulture)); return this; }
        public Json Value(bool v) { Sep(); _sb.Append(v ? "true" : "false"); return this; }
        public Json Value(float v)
        {
            Sep();
            _sb.Append(float.IsNaN(v) || float.IsInfinity(v) ? "0" : Math.Round(v, 4).ToString("R", CultureInfo.InvariantCulture));
            return this;
        }
        public Json Null() { Sep(); _sb.Append("null"); return this; }
        public Json Raw(string raw) { Sep(); _sb.Append(raw); return this; }

        public Json Prop(string key, string v) => Key(key).Value(v);
        public Json Prop(string key, int v) => Key(key).Value(v);
        public Json Prop(string key, float v) => Key(key).Value(v);
        public Json Prop(string key, bool v) => Key(key).Value(v);

        public override string ToString() => _sb.ToString();

        private void Sep()
        {
            if (_afterKey) { _afterKey = false; return; }
            if (_first.Count == 0) return;
            if (_first.Peek()) { _first.Pop(); _first.Push(false); }
            else _sb.Append(',');
        }

        private void WriteString(string s)
        {
            _sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) _sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else _sb.Append(c);
                        break;
                }
            }
            _sb.Append('"');
        }
    }
}
