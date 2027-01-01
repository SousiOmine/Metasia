using System;
using System.Collections;
using System.Reflection;
using System.Xml.Serialization;
using Metasia.Core.Objects;
using Metasia.Core.Coordinate.InterpolationLogic;
using System.Xml.Linq;
using Metasia.Core.Objects.AudioEffects;
using Metasia.Core.Objects.Clips;
using Metasia.Core.Objects.VisualEffects;

namespace Metasia.Core.Xml
{
    /// <summary>
    /// クリップ、エフェクト、タイムラインをXMLへ保存し、読み込むシリアライザー。
    /// 保存する型には公開の引数なしコンストラクターと、XmlSerializerで扱える公開メンバーが必要。
    /// 型はtypeId属性だけで決め、クリップとエフェクトにはtypeKind属性も付ける。
    /// タイムラインとレイヤーにはtypeIdだけを付け、型カタログに登録されていない型にはどちらも付けない。
    /// 保存するXMLにはxsi:typeを書かない。読み込み時はtypeIdから型を引き、xsi:typeはtypeIdのない旧形式のときだけ使う。
    /// 型IDが登録されていてtypeIdがある要素は、xsi:typeの値が一致しなくてもtypeIdの型として読み込む。
    /// </summary>
    public class MetasiaObjectXmlSerializer
    {
        private static readonly XNamespace XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";
        private const string UnknownXsiTypeAttributeName = "unknownXsiType";
        private static readonly object SerializerCacheLock = new();

        internal static TypeRegistry Registry { get; private set; } = new();
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Type, XmlSerializer> SerializerCache = new();
        private static XmlAttributeOverrides? _attributeOverrides;
        private static TypeRegistry? _cachedRegistry;
        private static long _cachedRegistryVersion = -1;

        public static void Initialize(TypeRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            lock (SerializerCacheLock)
            {
                Registry = registry;
                SerializerCache.Clear();
                _attributeOverrides = null;
                _cachedRegistry = null;
                _cachedRegistryVersion = -1;
            }
        }

        static MetasiaObjectXmlSerializer()
        {
            // デフォルトでMetasia.Coreの型を登録
            Registry.RegisterAssemblyTypes("metasia/core", typeof(IMetasiaObject).Assembly);
            Registry.RegisterAssemblyTypes("metasia/core", typeof(IInterpolationLogic).Assembly);
        }

        public static string Serialize(IMetasiaObject obj)
        {
            ArgumentNullException.ThrowIfNull(obj);
            var snapshot = Registry.GetSnapshot();
            var doc = new XDocument();
            var xmlSerializer = GetSerializer(obj.GetType(), snapshot);
            using (var writer = doc.CreateWriter())
            {
                xmlSerializer.Serialize(writer, obj);
            }

            var processedRoot = PostProcessSerialized(doc.Root!, snapshot);
            ApplySerializedTypeMetadata(processedRoot, snapshot, obj.GetType());
            RemoveXsiTypeAttribute(processedRoot);
            return processedRoot.ToString();
        }

        public static T Deserialize<T>(string xml) where T : class, IMetasiaObject
        {
            return (T)Deserialize(typeof(T), xml);
        }

        public static IMetasiaObject Deserialize(Type type, string xml)
        {
            ArgumentNullException.ThrowIfNull(type);
            ArgumentNullException.ThrowIfNull(xml);
            if (string.IsNullOrWhiteSpace(xml))
            {
                throw new ArgumentException("XMLが空です。", nameof(xml));
            }

            var snapshot = Registry.GetSnapshot();
            var doc = XDocument.Parse(xml);
            doc = new XDocument(PreProcessDeserialized(doc.Root!, snapshot));

            XmlSerializer serializer = GetSerializer(type, snapshot);
            using (var reader = new StringReader(doc.ToString()))
            {
                var result = serializer.Deserialize(reader) as IMetasiaObject;
                if (result is null)
                    throw new InvalidOperationException($"デシリアライズに失敗しました。型: {type.Name}");
                return result;
            }
        }

        /// <summary>
        /// 不明型を元のxmlで保存したり、要素に属性を追加したりする
        /// </summary>
        /// <param name="element"></param>
        /// <returns></returns>
        private static XElement PostProcessSerialized(XElement? element, TypeRegistrySnapshot snapshot)
        {
            if (element is null) return new XElement("null");

            if (TryRestoreUnknownElement(element, out var restoredUnknownElement))
            {
                return restoredUnknownElement;
            }

            var processed = new XElement(element.Name, element.Attributes());
            foreach (var node in element.Nodes())
            {
                if (node is XElement childElement)
                {
                    var processedChild = PostProcessSerialized(childElement, snapshot);
                    ApplySerializedTypeMetadata(processedChild, snapshot);
                    RemoveXsiTypeAttribute(processedChild);
                    processed.Add(processedChild);
                }
                else
                {
                    processed.Add(CloneNode(node));
                }
            }

            return processed;
        }

        private static XElement PreProcessDeserialized(XElement element, TypeRegistrySnapshot snapshot)
        {
            string? typeId = element.Attribute("typeId")?.Value;

            if (typeId is not null)
            {
                var type = snapshot.GetType(typeId);
                if (type is null)
                {
                    string? typeKind = element.Attribute("typeKind")?.Value;
                    if (typeKind is null)
                    {
                        throw new InvalidOperationException($"型ID '{typeId}' は登録されていません。");
                    }

                    string unknownElementName = typeKind switch
                    {
                        "Clip" => nameof(UnknownClipObject),
                        "VisualEffect" => nameof(UnknownVisualEffect),
                        "AudioEffect" => nameof(UnknownAudioEffect),
                        _ => throw new InvalidOperationException($"Unknown typeKind: {typeKind}")
                    };

                    return RenameElementForUnknownWrapper(element, unknownElementName);
                }

                var resolved = new XElement(element.Name, element.Attributes());
                var xmlTypeName = snapshot.GetXmlTypeName(type);
                if (xmlTypeName is not null)
                {
                    resolved.SetAttributeValue(XsiNamespace + "type", xmlTypeName);
                }
                foreach (var node in element.Nodes())
                {
                    if (node is XElement childElement)
                    {
                        resolved.Add(PreProcessDeserialized(childElement, snapshot));
                    }
                    else
                    {
                        resolved.Add(CloneNode(node));
                    }
                }
                return resolved;
            }

            var processed = new XElement(element.Name, element.Attributes());
            foreach (var node in element.Nodes())
            {
                if (node is XElement childElement)
                {
                    processed.Add(PreProcessDeserialized(childElement, snapshot));
                }
                else
                {
                    processed.Add(CloneNode(node));
                }
            }

            return processed;
        }

        private static bool TryRestoreUnknownElement(XElement element, out XElement restoredElement)
        {
            restoredElement = null!;
            string? baseElementName = GetBaseElementNameFromUnknownWrapperName(element.Name.LocalName);
            if (baseElementName is null)
            {
                return false;
            }

            restoredElement = RestoreUnknownWrapperElement(element, baseElementName);
            return true;
        }

        private static void ApplySerializedTypeMetadata(XElement element, TypeRegistrySnapshot snapshot, Type? actualType = null)
        {
            // 未知型として保持していた要素は元のtypeIdをすでに持っているため、そのままにする
            if (element.Attribute("typeId") is not null)
            {
                return;
            }

            actualType ??= ResolveSerializedType(element, snapshot);

            if (actualType is null)
            {
                return;
            }

            var typeId = snapshot.GetTypeId(actualType);
            if (typeId is not null)
            {
                element.SetAttributeValue("typeId", typeId);
            }

            var typeKind = GetTypeKind(actualType);
            if (typeKind is not null)
            {
                element.SetAttributeValue("typeKind", typeKind);
            }
        }

        private static Type? ResolveSerializedType(XElement element, TypeRegistrySnapshot snapshot)
        {
            var xsiTypeValue = element.Attribute(XsiNamespace + "type")?.Value;
            var typeName = xsiTypeValue is not null
                ? xsiTypeValue.Split(':').LastOrDefault()
                : element.Name.LocalName;
            return typeName is null ? null : snapshot.GetTypeByXmlTypeName(typeName);
        }

        private static void RemoveXsiTypeAttribute(XElement element)
        {
            element.Attribute(XsiNamespace + "type")?.Remove();
        }

        private static string? GetTypeKind(Type type)
        {
            if (typeof(ClipObject).IsAssignableFrom(type))
            {
                return "Clip";
            }

            if (typeof(VisualEffectBase).IsAssignableFrom(type))
            {
                return "VisualEffect";
            }

            if (typeof(AudioEffectBase).IsAssignableFrom(type))
            {
                return "AudioEffect";
            }

            return null;
        }

        private static string? GetBaseElementNameFromUnknownWrapperName(string elementName)
        {
            return elementName switch
            {
                nameof(UnknownClipObject) => nameof(ClipObject),
                nameof(UnknownVisualEffect) => nameof(VisualEffectBase),
                nameof(UnknownAudioEffect) => nameof(AudioEffectBase),
                _ => null
            };
        }

        private static XElement RenameElementForUnknownWrapper(XElement element, string wrapperName)
        {
            return new XElement(
                element.Name.Namespace + wrapperName,
                element.Attributes().Select(PrepareAttributeForUnknownWrapper),
                element.Nodes().Select(CloneNodeForRename));
        }

        private static XElement RestoreUnknownWrapperElement(XElement element, string baseElementName)
        {
            return new XElement(
                element.Name.Namespace + baseElementName,
                element.Attributes().Select(RestoreAttributeFromUnknownWrapper).OfType<XAttribute>(),
                element.Nodes().Select(CloneNodeForRename));
        }

        private static object CloneNodeForRename(XNode node)
        {
            return node is XElement childElement
                ? new XElement(childElement)
                : CloneNode(node);
        }

        private static XAttribute PrepareAttributeForUnknownWrapper(XAttribute attribute)
        {
            return attribute.Name == XsiNamespace + "type"
                ? new XAttribute(UnknownXsiTypeAttributeName, attribute.Value)
                : new XAttribute(attribute);
        }

        private static XAttribute? RestoreAttributeFromUnknownWrapper(XAttribute attribute)
        {
            return attribute.Name.LocalName == UnknownXsiTypeAttributeName && attribute.Name.Namespace == XNamespace.None
                ? null
                : new XAttribute(attribute);
        }

        private static object CloneNode(XNode node)
        {
            return node switch
            {
                XCData cdata => new XCData(cdata.Value),
                XText text => new XText(text.Value),
                XComment comment => new XComment(comment.Value),
                XProcessingInstruction instruction => new XProcessingInstruction(instruction.Target, instruction.Data),
                XDocumentType documentType => new XDocumentType(documentType.Name, documentType.PublicId, documentType.SystemId, documentType.InternalSubset),
                _ => throw new NotSupportedException($"Unsupported XML node type: {node.GetType().Name}")
            };
        }

        private static XmlSerializer GetSerializer(Type rootType, TypeRegistrySnapshot snapshot)
        {
            lock (SerializerCacheLock)
            {
                if (_cachedRegistry != Registry
                    || _cachedRegistryVersion != snapshot.Version
                    || _attributeOverrides is null)
                {
                    SerializerCache.Clear();
                    _attributeOverrides = BuildAttributeOverrides(snapshot);
                    _cachedRegistry = Registry;
                    _cachedRegistryVersion = snapshot.Version;
                }
                else if (SerializerCache.TryGetValue(rootType, out var existing))
                {
                    return existing;
                }

                var serializer = new XmlSerializer(
                    rootType,
                    _attributeOverrides,
                    snapshot.Types.ToArray(),
                    new XmlRootAttribute(rootType.Name),
                    defaultNamespace: null);

                SerializerCache.Add(rootType, serializer);
                return serializer;
            }
        }

        private static XmlAttributeOverrides BuildAttributeOverrides(TypeRegistrySnapshot snapshot)
        {
            var overrides = new XmlAttributeOverrides();
            foreach (var type in snapshot.Types)
            {
                var xmlTypeName = snapshot.GetXmlTypeName(type);
                if (xmlTypeName is not null && !string.Equals(xmlTypeName, type.Name, StringComparison.Ordinal))
                {
                    var typeAttributes = new XmlAttributes
                    {
                        XmlType = new XmlTypeAttribute(xmlTypeName)
                    };
                    overrides.Add(type, typeAttributes);
                }

                foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
                {
                    if (property.GetIndexParameters().Length > 0 || !property.CanRead)
                    {
                        continue;
                    }

                    if (property.GetCustomAttribute<XmlIgnoreAttribute>() is not null)
                    {
                        continue;
                    }

                    if (!TryGetCollectionElementType(property.PropertyType, out var elementType))
                    {
                        continue;
                    }

                    var xmlAttributes = CreateCollectionItemOverrides(elementType);
                    if (xmlAttributes is null)
                    {
                        continue;
                    }

                    if (property.GetCustomAttribute<XmlArrayAttribute>() is { } xmlArray)
                    {
                        var copiedArray = new XmlArrayAttribute(xmlArray.ElementName)
                        {
                            IsNullable = xmlArray.IsNullable,
                            Namespace = xmlArray.Namespace,
                            Form = xmlArray.Form
                        };
                        if (xmlArray.Order >= 0)
                        {
                            copiedArray.Order = xmlArray.Order;
                        }
                        xmlAttributes.XmlArray = copiedArray;
                    }

                    overrides.Add(type, property.Name, xmlAttributes);
                }
            }

            return overrides;
        }

        private static bool TryGetCollectionElementType(Type propertyType, out Type elementType)
        {
            elementType = null!;

            if (propertyType.IsArray)
            {
                elementType = propertyType.GetElementType()!;
                return true;
            }

            if (propertyType.IsGenericType)
            {
                var genericArguments = propertyType.GetGenericArguments();
                if (genericArguments.Length == 1 && typeof(IEnumerable).IsAssignableFrom(propertyType))
                {
                    elementType = genericArguments[0];
                    return true;
                }
            }

            return false;
        }

        private static XmlAttributes? CreateCollectionItemOverrides(Type elementType)
        {
            if (elementType == typeof(ClipObject))
            {
                return CreateXmlArrayItemAttributes(typeof(ClipObject), typeof(UnknownClipObject));
            }

            if (elementType == typeof(AudioEffectBase))
            {
                return CreateXmlArrayItemAttributes(typeof(AudioEffectBase), typeof(UnknownAudioEffect));
            }

            if (elementType == typeof(VisualEffectBase))
            {
                return CreateXmlArrayItemAttributes(typeof(VisualEffectBase), typeof(UnknownVisualEffect));
            }

            return null;
        }

        private static XmlAttributes CreateXmlArrayItemAttributes(Type baseType, Type unknownType)
        {
            var attributes = new XmlAttributes();
            attributes.XmlArrayItems.Add(new XmlArrayItemAttribute(baseType.Name, baseType));
            attributes.XmlArrayItems.Add(new XmlArrayItemAttribute(unknownType.Name, unknownType));
            return attributes;
        }
    }
}
