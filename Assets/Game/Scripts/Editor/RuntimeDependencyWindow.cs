using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEditor;
using UnityEngine;

public sealed class RuntimeDependencyWindow : EditorWindow
{
    const string Root = "Assets/Game/Scripts/Runtime/";
    const BindingFlags Members = BindingFlags.DeclaredOnly | BindingFlags.Public |
        BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static readonly Dictionary<short, OpCode> Opcodes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.FieldType == typeof(OpCode)).Select(f => (OpCode)f.GetValue(null))
        .GroupBy(op => op.Value).ToDictionary(g => g.Key, g => g.First());
    Dictionary<Type, string> groups;
    Dictionary<Type, HashSet<Type>> graph;
    List<List<Type>> cycles;
    Vector2 scroll;
    string selected;

    [MenuItem("Tools/AINPC/Runtime Dependency Graph")]
    static void Open() => GetWindow<RuntimeDependencyWindow>("Runtime Dependencies");

    void OnEnable() => Analyze();

    void Analyze()
    {
        groups = new Dictionary<Type, string>();
        foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { Root.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var type = AssetDatabase.LoadAssetAtPath<MonoScript>(path)?.GetClass();
            if (type == null || (!type.IsClass && !type.IsInterface)) continue;
            string relative = path.Substring(Root.Length);
            int separator = relative.IndexOf('/');
            groups[type] = separator < 0 ? "Other" : relative.Substring(0, separator);
        }
        // Include auxiliary top-level and nested types declared in the runtime source files.
        var known = groups.Keys.ToArray();
        var nameGroups = new Dictionary<string, HashSet<string>>();
        foreach (string file in Directory.GetFiles(Root, "*.cs", SearchOption.AllDirectories))
        {
            string folder = file.Substring(Root.Length).Split('/', '\\')[0];
            foreach (System.Text.RegularExpressions.Match match in
                System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), @"\b(?:class|interface)\s+(\w+)"))
            {
                if (!nameGroups.TryGetValue(match.Groups[1].Value, out var locations))
                    nameGroups[match.Groups[1].Value] = locations = new HashSet<string>();
                locations.Add(folder);
            }
        }
        foreach (var type in known.Select(t => t.Assembly).Distinct().SelectMany(a => a.GetTypes()))
        {
            if ((!type.IsClass && !type.IsInterface) || groups.ContainsKey(type)) continue;
            string name = type.Name.Split('`')[0];
            if (type.DeclaringType != null && groups.TryGetValue(type.DeclaringType, out string parent))
                groups[type] = parent;
            else if (nameGroups.TryGetValue(name, out var locations) && locations.Count == 1)
                groups[type] = locations.First();
        }

        graph = groups.Keys.ToDictionary(t => t, ReadDependencies);
        cycles = FindCycles(graph);
    }

    HashSet<Type> ReadDependencies(Type source)
    {
        var references = new HashSet<Type>();
        void Add(Type type)
        {
            if (type == null) return;
            if (type.HasElementType) { Add(type.GetElementType()); return; }
            if (type.IsGenericType)
            {
                foreach (var arg in type.GetGenericArguments()) Add(arg);
                type = type.GetGenericTypeDefinition();
            }
            if (type != source && groups.ContainsKey(type)) references.Add(type);
        }
        Add(source.BaseType);
        foreach (var type in source.GetInterfaces()) Add(type);
        foreach (var field in source.GetFields(Members)) Add(field.FieldType);
        foreach (var method in source.GetMethods(Members).Cast<MethodBase>().Concat(source.GetConstructors(Members)))
        {
            if (method is MethodInfo info) Add(info.ReturnType);
            foreach (var parameter in method.GetParameters()) Add(parameter.ParameterType);
            foreach (var member in ReadOperands(method))
            {
                Add(member is Type type ? type : member.DeclaringType);
                if (member is MethodInfo called && called.IsGenericMethod)
                    foreach (var arg in called.GetGenericArguments()) Add(arg);
            }
        }
        return references;
    }

    static IEnumerable<MemberInfo> ReadOperands(MethodBase method)
    {
        var bytes = method.GetMethodBody()?.GetILAsByteArray();
        if (bytes == null) yield break;
        var typeArgs = method.DeclaringType?.GetGenericArguments();
        var methodArgs = method is MethodInfo info ? info.GetGenericArguments() : null;
        for (int offset = 0; offset < bytes.Length;)
        {
            short key = bytes[offset++];
            if (key == 0xfe) key = unchecked((short)(0xfe00 | bytes[offset++]));
            var operand = Opcodes[key].OperandType;
            switch (operand)
            {
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar: offset++; break;
                case OperandType.InlineVar: offset += 2; break;
                case OperandType.InlineI8:
                case OperandType.InlineR: offset += 8; break;
                case OperandType.InlineSwitch: offset += 4 + 4 * BitConverter.ToInt32(bytes, offset); break;
                default:
                    if (operand == OperandType.InlineMethod || operand == OperandType.InlineField ||
                        operand == OperandType.InlineType || operand == OperandType.InlineTok)
                    {
                        MemberInfo member = null;
                        try { member = method.Module.ResolveMember(BitConverter.ToInt32(bytes, offset), typeArgs, methodArgs); }
                        catch (ArgumentException) { }
                        if (member != null) yield return member;
                    }
                    offset += 4;
                    break;
            }
        }
    }

    static List<List<Type>> FindCycles(Dictionary<Type, HashSet<Type>> edges)
    {
        var index = new Dictionary<Type, int>();
        var low = new Dictionary<Type, int>();
        var stack = new Stack<Type>();
        var pending = new HashSet<Type>();
        var result = new List<List<Type>>();
        void Visit(Type node)
        {
            index[node] = low[node] = index.Count;
            stack.Push(node);
            pending.Add(node);
            foreach (var next in edges[node])
            {
                if (!index.ContainsKey(next)) { Visit(next); low[node] = Math.Min(low[node], low[next]); }
                else if (pending.Contains(next)) low[node] = Math.Min(low[node], index[next]);
            }
            if (low[node] != index[node]) return;
            var component = new List<Type>();
            Type member;
            do { member = stack.Pop(); pending.Remove(member); component.Add(member); } while (member != node);
            if (component.Count > 1) result.Add(component);
        }
        foreach (var node in edges.Keys) if (!index.ContainsKey(node)) Visit(node);
        return result.OrderByDescending(c => c.Count).ToList();
    }

    void OnGUI()
    {
        if (GUILayout.Button("분석 갱신", EditorStyles.toolbarButton)) Analyze();
        if (graph == null || graph.Count == 0) { EditorGUILayout.HelpBox("런타임 스크립트가 컴파일된 후 분석할 수 있습니다.", MessageType.Info); return; }
        var systems = groups.Values.Distinct().OrderBy(n => n).ToArray();
        var links = graph.SelectMany(pair => pair.Value.Select(target => (source: groups[pair.Key], target: groups[target])))
            .Where(edge => edge.source != edge.target).GroupBy(edge => edge).ToDictionary(g => g.Key, g => g.Count());
        float width = Mathf.Max(420, position.width - 330);
        float height = Mathf.Max(480, position.height - 62);
        using (new EditorGUILayout.HorizontalScope())
        {
            Rect board = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(false));
            DrawGraph(board, systems, links);
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(305)))
            {
                scroll = EditorGUILayout.BeginScrollView(scroll);
                GUILayout.Label("런타임 의존성 요약", EditorStyles.boldLabel);
                GUILayout.Label($"타입 {graph.Count} · 연결 {graph.Sum(p => p.Value.Count)}");
                GUILayout.Label($"시스템 간 연결 {links.Values.Sum()} · 순환 묶음 {cycles.Count}");
                GUILayout.Label("시스템 간 연결 상위", EditorStyles.boldLabel);
                foreach (var pair in links.OrderByDescending(p => p.Value).Take(12))
                    GUILayout.Label($"{pair.Key.source} → {pair.Key.target}   {pair.Value}");
                GUILayout.Label(selected == null ? "참조가 많은 타입" : selected + " 타입", EditorStyles.boldLabel);
                var incoming = graph.Values.SelectMany(v => v).GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
                foreach (var pair in graph.Where(p => selected == null || groups[p.Key] == selected)
                    .OrderByDescending(p => p.Value.Count + (incoming.TryGetValue(p.Key, out var n) ? n : 0)).Take(20))
                {
                    incoming.TryGetValue(pair.Key, out int count);
                    GUILayout.Label($"{pair.Key.Name}   in {count} / out {pair.Value.Count}", EditorStyles.wordWrappedLabel);
                }
                if (selected != null && GUILayout.Button("전체 타입 보기")) selected = null;
                foreach (var cycle in cycles)
                {
                    GUILayout.Label($"순환 묶음 · {cycle.Count}개", EditorStyles.boldLabel);
                    GUILayout.Label(string.Join(", ", cycle.Select(t => t.Name).OrderBy(n => n)), EditorStyles.wordWrappedLabel);
                }
                EditorGUILayout.EndScrollView();
            }
        }
        GUILayout.Label("파랑 = 단방향, 붉은색 = 양방향 · 숫자는 고유 타입 쌍 수 · 컴파일된 코드 기준", EditorStyles.miniLabel);
    }

    void DrawGraph(Rect board, string[] systems, Dictionary<(string source, string target), int> links)
    {
        EditorGUI.DrawRect(board, new Color(.09f, .11f, .15f));
        var nodes = new Dictionary<string, Vector2>();
        for (int i = 0; i < systems.Length; i++)
        {
            float a = Mathf.PI * 2 * i / systems.Length - Mathf.PI / 2;
            nodes[systems[i]] = board.center + new Vector2(Mathf.Cos(a) * (board.width / 2 - 70),
                Mathf.Sin(a) * (board.height / 2 - 34));
        }
        if (Event.current.type == UnityEngine.EventType.Repaint)
        {
            Handles.BeginGUI();
            foreach (var pair in links)
            {
                Vector2 from = nodes[pair.Key.source], to = nodes[pair.Key.target];
                Vector2 direction = (to - from).normalized;
                Vector2 side = new Vector2(-direction.y, direction.x);
                bool mutual = links.ContainsKey((pair.Key.target, pair.Key.source));
                float inset = 1f / Mathf.Max(Mathf.Abs(direction.x) / 63, Mathf.Abs(direction.y) / 20);
                Vector2 start = from + direction * inset + side * (mutual ? 5 : 0);
                Vector2 end = to - direction * inset + side * (mutual ? 5 : 0);
                if (Vector2.Dot(end - start, direction) <= 0) continue;
                Handles.color = mutual ? new Color(.82f, .33f, .40f, .7f) : new Color(.43f, .65f, .87f, .65f);
                Handles.DrawAAPolyLine(1.5f, start, end);
                Handles.DrawAAConvexPolygon(end, end - direction * 9 + side * 4, end - direction * 9 - side * 4);
                Vector2 badge = Vector2.Lerp(start, end, .63f);
                GUI.Label(new Rect(badge.x, badge.y, 30, 18), pair.Value.ToString(), EditorStyles.miniLabel);
            }
            Handles.EndGUI();
        }
        foreach (var pair in nodes)
        {
            int count = groups.Values.Count(g => g == pair.Key);
            if (GUI.Button(new Rect(pair.Value.x - 63, pair.Value.y - 20, 126, 40), $"{pair.Key}\n{count} 타입"))
                selected = pair.Key;
        }
    }

    public static void Verify()
    {
        var window = CreateInstance<RuntimeDependencyWindow>();
        try
        {
            if (!window.graph.TryGetValue(typeof(ControlManager), out var outgoing) ||
                !outgoing.Contains(typeof(EmotionSystem)) || window.groups.Values.Distinct().Count() < 11)
                throw new InvalidOperationException("Runtime dependency graph missed a known reference or system.");
            Debug.Log($"RUNTIME_GRAPH_PASS types={window.graph.Count}, edges={window.graph.Sum(p => p.Value.Count)}, cycles={window.cycles.Count}");
            Directory.CreateDirectory("VerificationResults");
            File.WriteAllLines("VerificationResults/runtime-graph.tsv", window.graph.SelectMany(pair =>
                new[] { $"type\t{window.groups[pair.Key]}\t{pair.Key.FullName}" }.Concat(pair.Value.Select(target =>
                    $"edge\t{window.groups[pair.Key]}\t{window.groups[target]}\t{pair.Key.FullName}\t{target.FullName}")))
                .Concat(window.cycles.Select(cycle => $"cycle\t{cycle.Count}")));
        }
        finally { DestroyImmediate(window); }
    }
}
