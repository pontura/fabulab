using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Yaguar.FirebaseRest
{
    // Applies the data of a "patch" event of a StreamListener to an object: each property of the JSON sets the public
    // field or property of the same name. Dates are kept as they come: the app stores ISO timestamps as strings, and
    // parsing them as DateTime would turn them into culture formatted text (ex: "11/24/2026 23:19:28")
    public static class StreamPatch
    {
        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings { DateParseHandling = DateParseHandling.None };

        public static void ApplyTo(object target, string json)
        {
            JObject patch = JsonConvert.DeserializeObject<JObject>(json, Settings);
            if (patch == null)
                return;
            System.Type type = target.GetType();
            foreach (JProperty prop in patch.Properties()) {
                FieldInfo field = type.GetField(prop.Name, BindingFlags.Public | BindingFlags.Instance);
                if (field != null)
                    field.SetValue(target, ValueOf(prop.Value, field.FieldType));

                PropertyInfo property = type.GetProperty(prop.Name, BindingFlags.Public | BindingFlags.Instance);
                if (property != null && property.CanWrite)
                    property.SetValue(target, ValueOf(prop.Value, property.PropertyType));
            }
        }

        // Applies a "put" of a whole item to the object it already is (so whoever holds it sees the change): the fields
        // that come are set, and the fields of the server schema (serverType: the class saved to the server) that do
        // not come were removed, so they get their default value. Local fields (not in the schema, ex: thumb) are kept
        public static void Replace(object target, string json, System.Type serverType)
        {
            JObject item = JsonConvert.DeserializeObject<JObject>(json, Settings);
            if (item == null)
                return;
            System.Type type = target.GetType();
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) {
                JToken value = item[field.Name];
                if (value != null)
                    field.SetValue(target, ValueOf(value, field.FieldType));
                else if (serverType.GetField(field.Name, BindingFlags.Public | BindingFlags.Instance) != null)
                    field.SetValue(target, ValueOf(null, field.FieldType));
            }
        }

        // A removed field (null) leaves the default value: 0 / false for numbers and flags, null for the rest
        static object ValueOf(JToken value, System.Type type)
        {
            if (value == null || value.Type == JTokenType.Null)
                return type.IsValueType ? System.Activator.CreateInstance(type) : null;
            return value.ToObject(type, JsonSerializer.CreateDefault(Settings));
        }
    }
}
