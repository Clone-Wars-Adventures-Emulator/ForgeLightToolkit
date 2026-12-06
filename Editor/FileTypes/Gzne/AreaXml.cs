using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

namespace ForgeLightToolkit.Editor.FileTypes.Gzne {
    public enum EnumAreaShape {
        [XmlEnum("box")] box,
        [XmlEnum("sphere")] sphere,
        [XmlEnum("dome")] dome,
        [XmlEnum("floor")] floor
    }

    [XmlRoot("AreaDefinition")]
    [Serializable]
    public class AreaXml {
        [XmlElement("Property")]
        public Property[] properties;

        [XmlAttribute]
        public string name;
        [XmlAttribute]
        public ushort id;
        [XmlAttribute]
        public EnumAreaShape shape;

        // optional from here down
        [XmlAttribute]
        public int x1;
        [XmlAttribute]
        public int y1;
        [XmlAttribute]
        public int z1;
        [XmlAttribute]
        public int x2;
        [XmlAttribute]
        public int y2;
        [XmlAttribute]
        public int z2;
        [XmlAttribute]
        public int radius;
        // TODO: delete this
        public override string ToString() {
            var propertyStrings = from prop in GetType().GetProperties()
                                  select $"{prop.Name}={prop.GetValue(this)}";
            return string.Join(", ", propertyStrings);
        }

        public static AreaXml[] Read(string filePath) {
            var list = new List<AreaXml>();
            var izer = new XmlSerializer(typeof(AreaXml));
            using var fs = File.OpenRead(filePath);
            using var reader = XmlReader.Create(fs, new() { ConformanceLevel = ConformanceLevel.Fragment });
            reader.MoveToFirstAttribute();

            while (!reader.EOF) {
                if (reader.NodeType == XmlNodeType.Element) {
                    list.Add((AreaXml) izer.Deserialize(reader));
                } else {
                    reader.Read();
                }
            }

            return list.ToArray();
        }
    }

    public enum EnumAreaPropertyType {
        [XmlEnum("Sound(Background)")] Sound,
        [XmlEnum("Music(Background)")] Music,
        [XmlEnum("RandomEffect")] RandomEffect,
        [XmlEnum("CompositeEffect")] CompositeEffect,
        [XmlEnum("RoomType")] RoomType,
        [XmlEnum("Physics")] Physics,
    }

    [Serializable]
    public class Property {
        // required for all props
        [XmlAttribute]
        public EnumAreaPropertyType type; // likely an enum
        [XmlAttribute]
        public ushort id;

        // optional, i feel like this is determined by the type
        [XmlAttribute] public int TrackId;
        [XmlAttribute] public int SoundDefinitionId;
        [XmlAttribute] public int FinishPlaying;
        [XmlAttribute] public float RetriggerDelay;
        [XmlAttribute] public int RoomTypeId;
        [XmlAttribute] public int CompositeEffectDefId;
        [XmlAttribute] public float effectLocOffsetX;
        [XmlAttribute] public float effectLocOffsetY;
        [XmlAttribute] public float effectLocOffsetZ;
        [XmlAttribute] public float effectRotationH;
        [XmlAttribute] public float effectRotationP;
        [XmlAttribute] public float effectRotationR;
        [XmlAttribute] public float effectScale;
        [XmlAttribute] public float JumpHeightScalar;
        [XmlAttribute] public float GravityScalar;
        [XmlAttribute] public float BounceScalar;
        [XmlAttribute] public float BounceVelocityCap;
        [XmlAttribute] public int AutoJump;
        [XmlAttribute] public float MinDistance;
        [XmlAttribute] public float MaxDistance;
        [XmlAttribute] public float MinFrequency;
        [XmlAttribute] public float MaxFrequency;
        [XmlAttribute] public int OnlyPlaceInFrontOfCamera;
        [XmlAttribute] public int PlaceOnGround;
        [XmlAttribute] public int RandomizeY;
        [XmlAttribute] public int AreaRelative;

        // TODO: delete this
        public override string ToString() {
            var propertyStrings = from prop in GetType().GetProperties()
                                  select $"{prop.Name}={prop.GetValue(this)}";
            return string.Join(", ", propertyStrings);
        }
    }
}
