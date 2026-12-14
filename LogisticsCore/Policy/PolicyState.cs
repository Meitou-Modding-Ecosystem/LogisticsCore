using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Logistics.Core.Policy;

/// <summary>
/// The trade policy's state in the save (docs/logistics-core.md "Save"): every field of its parts (<see cref="Parts"/>) but the links between
/// them, the network and the roads measured at the start, written by reflection. Objects two fields share stay shared (<c>$id</c>,
/// <c>$ref</c>); collections keep their order. Reading fills the parts of a freshly built policy in place.
/// </summary>
static class PolicyState
{
    #region Parts

    /// <summary>
    /// The policy's parts: each is written as its own entry, and a field holding one is a link, never written.
    /// </summary>
    static readonly Type[] Parts =
    [
        typeof(TradeRun), typeof(RaidRun), typeof(Roads), typeof(LevySquads), typeof(DefenceSquads), typeof(MinorFactions), typeof(Signatures),
        typeof(RoadRisk), typeof(FacilityReview), typeof(GoodsLedger), typeof(Criminality),
    ];

    /// <summary>
    /// Fields the constructor measures from the map and nothing changes after (the roads between nodes, faction lists): rebuilt on load.
    /// </summary>
    static readonly HashSet<string> Measured =
    [
        "_network", "_name", "_majors", "_days", "_routeLengths", "_edges", "_extraNodes", "_lengths", "_routes", "_raiderNodes",
        "_maker", "_seed",
    ];

    /// <summary>
    /// The policy's parts reachable from <paramref name="run"/>, by type name.
    /// </summary>
    static SortedDictionary<string, object> PartsOf(TradeRun run)
    {
        var parts = new SortedDictionary<string, object>(StringComparer.Ordinal);
        var queue = new Queue<object>([run]);
        while (queue.Count > 0)
        {
            var part = queue.Dequeue();
            if (!parts.TryAdd(part.GetType().Name, part)) continue;

            foreach (var f in Fields(part.GetType()))
            {
                if (IsPart(f.FieldType) && f.GetValue(part) is { } linked) queue.Enqueue(linked);
            }
        }

        return parts;
    }

    /// <summary>
    /// Whether a type is one of the <see cref="Parts"/>.
    /// </summary>
    static bool IsPart(Type type) => Array.IndexOf(Parts, type) >= 0;

    /// <summary>
    /// A type's instance fields, its bases' included, in declaration order.
    /// </summary>
    static IEnumerable<FieldInfo> Fields(Type type)
    {
        for (var t = type; t is not null && t != typeof(object); t = t.BaseType)
        {
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                yield return f;
        }
    }

    /// <summary>
    /// The fields of a part that are saved: not links, not measured, no delegates.
    /// </summary>
    static IEnumerable<FieldInfo> Saved(Type part) => Fields(part).Where(f => !IsPart(f.FieldType) && !Measured.Contains(f.Name) && !HasDelegate(f.FieldType));

    /// <summary>
    /// Whether a type is or holds a delegate (a cache of price functions).
    /// </summary>
    static bool HasDelegate(Type type) =>
        typeof(Delegate).IsAssignableFrom(type) || type.IsGenericType && type.GetGenericArguments().Any(HasDelegate);

    #endregion

    #region Write

    /// <summary>
    /// The policy's state.
    /// </summary>
    public static JsonObject Write(TradeRun run)
    {
        var writer = new Writer();
        var root = new JsonObject();
        foreach (var (name, part) in PartsOf(run))
        {
            var fields = new JsonObject();
            foreach (var f in Saved(part.GetType())) fields[f.Name] = writer.Value(f.FieldType, f.GetValue(part));
            root[name] = fields;
        }

        return root;
    }

    /// <summary>
    /// Writes values, keeping shared objects shared.
    /// </summary>
    sealed class Writer
    {
        /// <summary>
        /// The objects written so far, by their id.
        /// </summary>
        readonly Dictionary<object, int> _ids = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// A value declared as <paramref name="declared"/>.
        /// </summary>
        public JsonNode? Value(Type declared, object? value)
        {
            if (value is null) return null;

            var type = value.GetType();
            var node = Plain(type, value);
            bool known = Concrete(declared) == type || Nullable.GetUnderlyingType(declared) == type || ReadAsDeclared(declared, type);
            return known ? node : new JsonObject { ["$t"] = Name(type), ["v"] = node };
        }

        /// <summary>
        /// Whether a collection of <paramref name="type"/> held as the interface <paramref name="declared"/> is read back as the interface's
        /// concrete type (<see cref="Concrete"/>): a type that can't be made empty, such as a collection expression's read-only list.
        /// </summary>
        static bool ReadAsDeclared(Type declared, Type type) => declared.IsInterface && typeof(IEnumerable).IsAssignableFrom(type) && !type.IsArray
            && type.GetConstructor(Type.EmptyTypes) is null;

        /// <summary>
        /// A value of its own type.
        /// </summary>
        JsonNode? Plain(Type type, object value)
        {
            if (Scalar(type)) return ScalarNode(value);
            if (type.IsGenericType && type.GetGenericTypeDefinition().FullName!.StartsWith("System.ValueTuple", StringComparison.Ordinal))
                return new JsonArray([.. Fields(type).Select(f => Value(f.FieldType, f.GetValue(value)))]);
            if (value is IDictionary dictionary) return Dictionary(type, dictionary);
            if (value is IEnumerable items and not string) return List(type, items);

            return Object(type, value);
        }

        /// <summary>
        /// A dictionary as its entries in order, each <c>[key, value]</c>. A hash dictionary is first rebuilt in that order (<see cref="Compact"/>).
        /// </summary>
        JsonArray Dictionary(Type type, IDictionary dictionary)
        {
            var (key, val) = KeyValue(type);
            var entries = Entries(dictionary);
            if (Hashed(type))
            {
                dictionary.Clear();
                foreach (var e in entries) dictionary.Add(e.Key, e.Value);
            }

            var array = new JsonArray();
            foreach (var e in entries) array.Add(new JsonArray(Value(key, e.Key), Value(val, e.Value)));
            return array;
        }

        /// <summary>
        /// A dictionary's entries in its own order.
        /// </summary>
        static List<DictionaryEntry> Entries(IDictionary dictionary)
        {
            var entries = new List<DictionaryEntry>(dictionary.Count);
            var e = dictionary.GetEnumerator();
            while (e.MoveNext()) entries.Add(e.Entry);
            return entries;
        }

        /// <summary>
        /// A list, set or array as its items in order. A hash set is first rebuilt in that order (<see cref="Compact"/>).
        /// </summary>
        JsonArray List(Type type, IEnumerable items)
        {
            var item = ItemType(type);
            var all = items.Cast<object>().ToList();
            if (Hashed(type)) Compact(type, items, all);

            var list = new JsonArray();
            foreach (var i in all) list.Add(Value(item, i));
            return list;
        }

        /// <summary>
        /// Rebuilds a hash set from its items in their order. A hash collection that lost entries fills the gaps with later ones, so its order
        /// differs from the same items added afresh, as a load adds them; rebuilt, the running world's collection orders as the loaded one does,
        /// and both run on alike.
        /// </summary>
        static void Compact(Type type, object set, List<object> items)
        {
            type.GetMethod("Clear")!.Invoke(set, null);
            var add = type.GetMethod("Add")!;
            foreach (var i in items) add.Invoke(set, [i]);
        }

        /// <summary>
        /// Whether a collection type is a hash dictionary or set, whose order depends on the entries it lost.
        /// </summary>
        static bool Hashed(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() is var g
            && (g == typeof(Dictionary<,>) || g == typeof(HashSet<>));

        /// <summary>
        /// An object as its fields, or a reference to it when written before.
        /// </summary>
        JsonObject Object(Type type, object value)
        {
            if (!type.IsValueType && _ids.TryGetValue(value, out int seen)) return new JsonObject { ["$ref"] = seen };

            var node = new JsonObject();
            if (!type.IsValueType)
            {
                _ids[value] = _ids.Count + 1;
                node["$id"] = _ids[value];
            }

            foreach (var f in Fields(type).Where(f => !HasDelegate(f.FieldType))) node[f.Name] = Value(f.FieldType, f.GetValue(value));
            return node;
        }
    }

    #endregion

    #region Read

    /// <summary>
    /// Fills the parts of a freshly built <paramref name="run"/> with a saved state; a part or field the save lacks keeps its built value.
    /// </summary>
    public static void Read(TradeRun run, JsonObject root)
    {
        var reader = new Reader();
        foreach (var (name, part) in PartsOf(run))
        {
            if (root[name] is not JsonObject fields) continue;

            foreach (var f in Saved(part.GetType()))
            {
                if (!fields.TryGetPropertyValue(f.Name, out var node)) continue;

                reader.Into(part, f, node);
            }
        }
    }

    /// <summary>
    /// Reads values, rebuilding shared objects once.
    /// </summary>
    sealed class Reader
    {
        /// <summary>
        /// The objects read so far, by their id.
        /// </summary>
        readonly Dictionary<int, object> _objects = [];

        /// <summary>
        /// Reads a field of <paramref name="owner"/>: a collection the field already holds is cleared and filled, so it keeps its comparer.
        /// </summary>
        public void Into(object owner, FieldInfo field, JsonNode? node)
        {
            var current = field.GetValue(owner);
            if (current is not null && node is JsonArray array && Fill(current, array)) return;

            field.SetValue(owner, Value(field.FieldType, node));
        }

        /// <summary>
        /// Clears and fills a mutable collection in place; false for anything else.
        /// </summary>
        bool Fill(object collection, JsonArray array)
        {
            var type = collection.GetType();
            if (collection is IDictionary dictionary && !type.IsArray)
            {
                var (key, val) = KeyValue(type);
                dictionary.Clear();
                foreach (var e in array) dictionary.Add(Value(key, e![0])!, Value(val, e[1]));
                return true;
            }

            if (collection is IList list && !type.IsArray && !list.IsFixedSize && !list.IsReadOnly)
            {
                list.Clear();
                foreach (var i in array) list.Add(Value(ItemType(type), i));
                return true;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(HashSet<>))
            {
                var item = ItemType(type);
                type.GetMethod("Clear")!.Invoke(collection, null);
                var add = type.GetMethod("Add")!;
                foreach (var i in array) add.Invoke(collection, [Value(item, i)]);
                return true;
            }

            return false;
        }

        /// <summary>
        /// A value declared as <paramref name="declared"/>.
        /// </summary>
        public object? Value(Type declared, JsonNode? node)
        {
            if (node is null) return null;
            if (node is JsonObject typed && typed.TryGetPropertyValue("$t", out var name))
                return Plain(Resolve(name!.GetValue<string>()), typed["v"]);

            return Plain(Concrete(declared), node);
        }

        /// <summary>
        /// A value of a known type.
        /// </summary>
        object? Plain(Type type, JsonNode? node)
        {
            if (node is null) return null;
            if (Nullable.GetUnderlyingType(type) is { } inner) return Plain(inner, node);
            if (type.IsEnum) return Enum.Parse(type, node.GetValue<string>());
            if (Scalar(type)) return ScalarValue(type, node.AsValue());
            if (type.IsGenericType && type.GetGenericTypeDefinition().FullName!.StartsWith("System.ValueTuple", StringComparison.Ordinal))
                return Tuple(type, node.AsArray());
            if (type.IsArray) return Array(type, node.AsArray());
            if (typeof(IDictionary).IsAssignableFrom(type) || typeof(IEnumerable).IsAssignableFrom(type) && type != typeof(string))
            {
                var made = New(type);
                Fill(made, node.AsArray());
                return made;
            }

            return Object(type, node.AsObject());
        }

        /// <summary>
        /// A value tuple from its items.
        /// </summary>
        object Tuple(Type type, JsonArray items)
        {
            object tuple = Activator.CreateInstance(type)!;
            var fields = Fields(type).ToList();
            for (int i = 0; i < fields.Count; i++) fields[i].SetValue(tuple, Value(fields[i].FieldType, items[i]));
            return tuple;
        }

        /// <summary>
        /// An array from its items.
        /// </summary>
        System.Array Array(Type type, JsonArray items)
        {
            var item = type.GetElementType()!;
            var array = System.Array.CreateInstance(item, items.Count);
            for (int i = 0; i < items.Count; i++) array.SetValue(Value(item, items[i]), i);
            return array;
        }

        /// <summary>
        /// An object from its fields, or the one read before under that id.
        /// </summary>
        object Object(Type type, JsonObject node)
        {
            if (node.TryGetPropertyValue("$ref", out var seen)) return _objects[seen!.GetValue<int>()];

            object made = RuntimeHelpers.GetUninitializedObject(type);
            if (node.TryGetPropertyValue("$id", out var id)) _objects[id!.GetValue<int>()] = made;
            foreach (var f in Fields(type).Where(f => !HasDelegate(f.FieldType)))
            {
                if (node.TryGetPropertyValue(f.Name, out var value)) f.SetValue(made, Value(f.FieldType, value));
            }

            return made;
        }

        /// <summary>
        /// An empty collection of a concrete type; string-keyed sorted ones compare ordinally.
        /// </summary>
        static object New(Type type)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() is var g
                && (g == typeof(SortedDictionary<,>) || g == typeof(SortedSet<>)) && type.GetGenericArguments()[0] == typeof(string))
                return Activator.CreateInstance(type, StringComparer.Ordinal)!;

            return Activator.CreateInstance(type)!;
        }
    }

    #endregion

    #region Types

    /// <summary>
    /// A scalar's JSON value: enums by name, a number that is not finite as text.
    /// </summary>
    static JsonNode ScalarNode(object value) => value switch
    {
        Enum e => JsonValue.Create(e.ToString()),
        double d when !double.IsFinite(d) => JsonValue.Create(d.ToString(CultureInfo.InvariantCulture)),
        float f when !float.IsFinite(f) => JsonValue.Create(f.ToString(CultureInfo.InvariantCulture)),
        string text => JsonValue.Create(text),
        _ => JsonSerializer.SerializeToNode(value, value.GetType())!,
    };

    /// <summary>
    /// A scalar from its JSON value (<see cref="ScalarNode"/>).
    /// </summary>
    static object? ScalarValue(Type type, JsonValue value)
    {
        if (value.GetValueKind() == JsonValueKind.String && type == typeof(double)) return double.Parse(value.GetValue<string>(), CultureInfo.InvariantCulture);
        if (value.GetValueKind() == JsonValueKind.String && type == typeof(float)) return float.Parse(value.GetValue<string>(), CultureInfo.InvariantCulture);

        return value.Deserialize(type);
    }

    /// <summary>
    /// Whether a type is written as one JSON value.
    /// </summary>
    static bool Scalar(Type type) => type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal);

    /// <summary>
    /// The concrete type a declared one is read as: lists for list interfaces, dictionaries for dictionary ones, sets for set ones.
    /// </summary>
    static Type Concrete(Type declared)
    {
        if (!declared.IsInterface || !declared.IsGenericType) return declared;

        var args = declared.GetGenericArguments();
        var g = declared.GetGenericTypeDefinition();
        if (g == typeof(IReadOnlyDictionary<,>) || g == typeof(IDictionary<,>)) return typeof(Dictionary<,>).MakeGenericType(args);
        if (g == typeof(IReadOnlySet<>) || g == typeof(ISet<>)) return typeof(HashSet<>).MakeGenericType(args);
        return typeof(List<>).MakeGenericType(args);
    }

    /// <summary>
    /// A dictionary type's key and value types.
    /// </summary>
    static (Type Key, Type Value) KeyValue(Type type)
    {
        var dict = type.GetInterfaces().Append(type)
            .First(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDictionary<,>));
        var args = dict.GetGenericArguments();
        return (args[0], args[1]);
    }

    /// <summary>
    /// A collection type's item type.
    /// </summary>
    static Type ItemType(Type type)
    {
        if (type.IsArray) return type.GetElementType()!;

        var items = type.GetInterfaces().Append(type).First(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
        return items.GetGenericArguments()[0];
    }

    /// <summary>
    /// A type's name in the save.
    /// </summary>
    static string Name(Type type) => type.AssemblyQualifiedName!;

    /// <summary>
    /// The type a save names.
    /// </summary>
    static Type Resolve(string name) => Type.GetType(name, throwOnError: true)!;

    #endregion
}
