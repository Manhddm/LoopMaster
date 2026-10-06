using System;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace LoopMaster.Core.Domain
{
    public static class JsonSettings
    {
       
        private static JsonSerializerSettings _default;

        /// <summary>Settings mặc định, dùng cho cả Load và Save.</summary>
        public static JsonSerializerSettings Default
        {
            get
            {
                if (_default == null)
                {
                    _default = new JsonSerializerSettings
                    {
                        Converters =
                        {
                            new Vector3Converter(),
                            new QuaternionConverter()
                        },
                        // Bỏ qua các field null để giữ JSON gọn nhẹ
                        NullValueHandling = NullValueHandling.Ignore
                    };
                }
                return _default;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  Custom Converters
    // ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Converter cho <see cref="Vector3"/>.
    /// Reads [x, y, z] or {"x": 1.0, "y": 0.5, "z": 0.0}.
    /// </summary>
    public class Vector3Converter : JsonConverter<Vector3>
    {
        public override Vector3 ReadJson(JsonReader reader, Type objectType,
            Vector3 existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.StartArray)
            {
                // Read directly from the reader to avoid allocating a JArray per vector.
                float arrayX = ReadArrayComponent(reader);
                float arrayY = ReadArrayComponent(reader);
                float arrayZ = ReadArrayComponent(reader);
                if (!ReadNextToken(reader) || reader.TokenType != JsonToken.EndArray)
                    throw new JsonSerializationException($"Vector3 requires exactly 3 numbers. Path '{reader.Path}'.");

                return new Vector3(arrayX, arrayY, arrayZ);
            }

            var obj = JObject.Load(reader);
            float x = obj["x"]?.Value<float>() ?? 0f;
            float y = obj["y"]?.Value<float>() ?? 0f;
            float z = obj["z"]?.Value<float>() ?? 0f;
            return new Vector3(x, y, z);
        }

        private static float ReadArrayComponent(JsonReader reader)
        {
            if (!ReadNextToken(reader) ||
                (reader.TokenType != JsonToken.Integer && reader.TokenType != JsonToken.Float))
                throw new JsonSerializationException($"Expected a number in Vector3 array. Path '{reader.Path}'.");

            return Convert.ToSingle(reader.Value, CultureInfo.InvariantCulture);
        }

        private static bool ReadNextToken(JsonReader reader)
        {
            while (reader.Read())
            {
                if (reader.TokenType != JsonToken.Comment)
                    return true;
            }

            return false;
        }

        public override void WriteJson(JsonWriter writer, Vector3 value, JsonSerializer serializer)
        {
            writer.WriteStartObject();
            writer.WritePropertyName("x"); writer.WriteValue(value.x);
            writer.WritePropertyName("y"); writer.WriteValue(value.y);
            writer.WritePropertyName("z"); writer.WriteValue(value.z);
            writer.WriteEndObject();
        }
    }

    /// <summary>
    /// Converter cho <see cref="Quaternion"/>.
    /// JSON format: {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}
    /// </summary>
    public class QuaternionConverter : JsonConverter<Quaternion>
    {
        public override Quaternion ReadJson(JsonReader reader, Type objectType,
            Quaternion existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            var obj = JObject.Load(reader);
            float x = obj["x"]?.Value<float>() ?? 0f;
            float y = obj["y"]?.Value<float>() ?? 0f;
            float z = obj["z"]?.Value<float>() ?? 0f;
            float w = obj["w"]?.Value<float>() ?? 1f;
            return new Quaternion(x, y, z, w);
        }

        public override void WriteJson(JsonWriter writer, Quaternion value, JsonSerializer serializer)
        {
            writer.WriteStartObject();
            writer.WritePropertyName("x"); writer.WriteValue(value.x);
            writer.WritePropertyName("y"); writer.WriteValue(value.y);
            writer.WritePropertyName("z"); writer.WriteValue(value.z);
            writer.WritePropertyName("w"); writer.WriteValue(value.w);
            writer.WriteEndObject();
        }
    }
}
