using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Cosmos.Kernel.System.Graphics;
using HolmiumOS.GUI.Controls;
using HolmiumOS.GUI;

namespace Holmium
{
    public sealed class DesignerControlDefinition
    {
        public string Type { get; set; }
        public string Name { get; set; }
        public string Text { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Visible { get; set; } = true;
        public string ToolTipText { get; set; } = "";
        public Dictionary<string, string> Properties { get; } = new Dictionary<string, string>(StringComparer.Ordinal);
        internal Png? CachedPicture { get; set; }
        internal Control? PreviewControl { get; set; }

        public DesignerControlDefinition(
            string type,
            string name,
            string text,
            int x,
            int y,
            int width,
            int height,
            bool visible = true,
            string toolTipText = "")
        {
            Type = type;
            Name = name;
            Text = text;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Visible = visible;
            ToolTipText = toolTipText ?? "";
        }
    }

    public sealed class DesignerProject
    {
        private const int MaximumControls = 128;
        private const int MaximumDimension = 4096;
        private const int MaximumProperties = 64;
        private const int MaximumPropertyValueLength = 4096;

        public string Name { get; set; }
        public int Width { get; set; } = 560;
        public int Height { get; set; } = 380;
        public List<DesignerControlDefinition> Controls { get; } = new List<DesignerControlDefinition>();

        public DesignerProject(string name)
        {
            Name = string.IsNullOrWhiteSpace(name) ? "Holmium App" : name.Trim();
        }

        public static DesignerProject CreateDefault(string name)
        {
            var project = new DesignerProject(name);
            project.Controls.Add(new DesignerControlDefinition("Label", "Label1", "Hello Holmium", 20, 20, 220, 30));
            project.Controls.Add(new DesignerControlDefinition("Button", "Button1", "Click me", 20, 72, 130, 42));
            for (int i = 0; i < project.Controls.Count; i++)
                DesignerControlFactory.EnsureDefaults(project.Controls[i]);
            return project;
        }

        public string SerializeDesignerFile()
        {
            Validate();
            var builder = new StringBuilder();
            builder.Append("HDF|3\n");
            builder.Append("FORM|").Append(Encode(Name)).Append('|')
                .Append(Width.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(Height.ToString(CultureInfo.InvariantCulture)).Append('\n');

            for (int i = 0; i < Controls.Count; i++)
            {
                DesignerControlDefinition control = Controls[i];
                builder.Append("CONTROL|").Append(control.Type).Append('|')
                    .Append(control.Name).Append('|').Append(Encode(control.Text)).Append('|')
                    .Append(control.X.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(control.Y.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(control.Width.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(control.Height.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(control.Visible ? "1" : "0").Append('|')
                    .Append(Encode(control.ToolTipText)).Append('|');

                var propertyNames = new List<string>(control.Properties.Keys);
                propertyNames.Sort(StringComparer.Ordinal);
                builder.Append(propertyNames.Count.ToString(CultureInfo.InvariantCulture));
                for (int propertyIndex = 0; propertyIndex < propertyNames.Count; propertyIndex++)
                {
                    string propertyName = propertyNames[propertyIndex];
                    builder.Append('|').Append(Encode(propertyName))
                        .Append('|').Append(Encode(control.Properties[propertyName]));
                }
                builder.Append('\n');
            }

            return builder.ToString();
        }

        public string SerializeManifest()
        {
            string safeName = (Name ?? "Holmium App").Replace('\r', ' ').Replace('\n', ' ').Trim();
            return "[Application]\nName=" + safeName + "\nIcon=application\n";
        }

        public static DesignerProject ParseDesignerFile(string contents)
        {
            if (string.IsNullOrEmpty(contents))
                throw new FormatException("Main.hdf is empty.");

            string[] lines = contents.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            bool versionOne = lines.Length >= 1 && lines[0] == "HDF|1";
            bool versionTwo = lines.Length >= 1 && lines[0] == "HDF|2";
            bool versionThree = lines.Length >= 1 && lines[0] == "HDF|3";
            if (lines.Length < 2 || (!versionOne && !versionTwo && !versionThree))
                throw new FormatException("Unsupported or invalid Main.hdf format.");

            string[] form = lines[1].Split('|');
            if (form.Length != 4 || form[0] != "FORM")
                throw new FormatException("Main.hdf is missing valid form metadata.");

            var project = new DesignerProject(Decode(form[1]))
            {
                Width = ParseInteger(form[2], "form width"),
                Height = ParseInteger(form[3], "form height")
            };

            for (int i = 2; i < lines.Length; i++)
            {
                string[] fields = lines[i].Split('|');
                if ((versionOne && fields.Length != 8) ||
                    (versionTwo && fields.Length != 10) ||
                    (versionThree && fields.Length < 11) ||
                    fields[0] != "CONTROL")
                    throw new FormatException("Invalid control entry in Main.hdf.");

                var control = new DesignerControlDefinition(
                    fields[1],
                    fields[2],
                    Decode(fields[3]),
                    ParseInteger(fields[4], "control X"),
                    ParseInteger(fields[5], "control Y"),
                    ParseInteger(fields[6], "control width"),
                    ParseInteger(fields[7], "control height"),
                    versionOne || ParseBoolean(fields[8]),
                    versionOne ? "" : Decode(fields[9]));
                DesignerControlFactory.EnsureDefaults(control);

                if (versionThree)
                {
                    int propertyCount = ParseInteger(fields[10], "property count");
                    if (propertyCount < 0 || propertyCount > MaximumProperties ||
                        fields.Length != 11 + propertyCount * 2)
                        throw new FormatException("Invalid property data in Main.hdf.");

                    var parsedProperties = new HashSet<string>(StringComparer.Ordinal);
                    for (int propertyIndex = 0; propertyIndex < propertyCount; propertyIndex++)
                    {
                        string propertyName = Decode(fields[11 + propertyIndex * 2]);
                        string propertyValue = Decode(fields[12 + propertyIndex * 2]);
                        if (propertyValue.Length > MaximumPropertyValueLength ||
                            !parsedProperties.Add(propertyName))
                            throw new FormatException("Invalid or duplicate control property in Main.hdf.");
                        control.Properties[propertyName] = propertyValue;
                    }
                }
                project.Controls.Add(control);
            }

            project.Validate();
            return project;
        }

        public static string ParseManifestName(string contents, string fallbackName)
        {
            string[] lines = (contents ?? "").Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("Name=", StringComparison.OrdinalIgnoreCase))
                {
                    string name = line.Substring(5).Trim();
                    if (!string.IsNullOrWhiteSpace(name))
                        return name;
                }
            }

            return fallbackName;
        }

        public void Validate()
        {
            if (Width <= 0 || Width > MaximumDimension || Height <= 0 || Height > MaximumDimension)
                throw new FormatException("Form size must be between 1 and 4096 pixels.");
            if (Controls.Count > MaximumControls)
                throw new FormatException("A form can contain at most 128 controls.");

            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Controls.Count; i++)
            {
                DesignerControlDefinition control = Controls[i];
                if (!DesignerControlFactory.IsSupportedType(control.Type))
                    throw new FormatException("Unsupported designer control type: " + control.Type);
                if (!IsIdentifier(control.Name))
                    throw new FormatException("Invalid control name: " + control.Name);
                if (!names.Add(control.Name))
                    throw new FormatException("Duplicate control name: " + control.Name);
                if (control.X < 0 || control.Y < 0 ||
                    control.Width <= 0 || control.Width > MaximumDimension ||
                    control.Height <= 0 || control.Height > MaximumDimension ||
                    control.X > MaximumDimension || control.Y > MaximumDimension ||
                    (long)control.X + control.Width > Width ||
                    (long)control.Y + control.Height > Height)
                    throw new FormatException("Control position or size is outside the supported range.");
                if (control.Text == null)
                    control.Text = "";
                if (control.ToolTipText == null)
                    control.ToolTipText = "";

                DesignerControlFactory.EnsureDefaults(control);
                if (control.Properties.Count > MaximumProperties)
                    throw new FormatException("A control contains too many properties.");
                foreach (KeyValuePair<string, string> property in control.Properties)
                {
                    if (!DesignerControlFactory.IsSpecificProperty(control.Type, property.Key) ||
                        property.Value == null ||
                        property.Value.Length > MaximumPropertyValueLength ||
                        !DesignerControlFactory.IsValidPropertyValue(control.Type, property.Key, property.Value))
                        throw new FormatException("Invalid " + property.Key + " property on " + control.Name + ".");
                }

                if (!DesignerControlFactory.AreRelatedPropertiesValid(control))
                    throw new FormatException("Invalid related property values on " + control.Name + ".");
            }
        }

        public static bool IsIdentifier(string value)
        {
            if (string.IsNullOrEmpty(value) || !(IsAsciiLetter(value[0]) || value[0] == '_'))
                return false;

            for (int i = 1; i < value.Length; i++)
            {
                char character = value[i];
                if (!IsAsciiLetter(character) && (character < '0' || character > '9') && character != '_')
                    return false;
            }

            return true;
        }

        private static bool IsAsciiLetter(char character) =>
            (character >= 'A' && character <= 'Z') || (character >= 'a' && character <= 'z');

        private static int ParseInteger(string value, string field)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result))
                throw new FormatException("Invalid " + field + " in Main.hdf.");
            return result;
        }

        private static bool ParseBoolean(string value)
        {
            if (value == "1") return true;
            if (value == "0") return false;
            throw new FormatException("Invalid visibility value in Main.hdf.");
        }

        private static string Encode(string value) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));

        private static string Decode(string value) =>
            Encoding.UTF8.GetString(Convert.FromBase64String(value));
    }
}
