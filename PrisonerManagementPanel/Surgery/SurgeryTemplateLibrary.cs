using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using PrisonerManagementPanel.Structure;
using PrisonerManagementPanel.Utils;
using RimWorld;
using Verse;

namespace PrisonerManagementPanel.Surgery;

// 全局手术方案模板库：独立于存档的冷存储。
public static class SurgeryTemplateLibrary
{
    private static List<SurgeryPolicy> _templates;
    private static int _nextId = 1;
    private static bool _loaded;

    // 当前已加载的文件路径，路径变化时自动重载
    private static string _loadedPath;

    // 全局模板文件的数据版本，用于未来格式迁移
    private const int CurrentDataVersion = 1;

    // 默认路径（Config 目录下）
    public static string DefaultFilePath =>
        Path.Combine(GenFilePaths.ConfigFolderPath, "PrisonerManagementPanel_SurgeryTemplates.xml");

    // 当前设置解析出的完整文件路径（供设置界面显示）
    public static string ResolvedFilePath => FilePath;

    // 检查当前路径是否可用；返回 null 表示可用，否则返回翻译 key
    public static string GetPathProblem()
    {
        string path = FilePath;
        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (Directory.Exists(path))
            {
                return "SurgeryTemplateFilePath_Problem";
            }

            if (File.Exists(path))
            {
                // 打开一次确认可读
                using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                }
            }

            return null;
        }
        catch (Exception)
        {
            return "SurgeryTemplateFilePath_Problem";
        }
    }

    private const string DefaultFileName = "PrisonerManagementPanel_SurgeryTemplates.xml";

    private static string FilePath
    {
        get
        {
            string configured = PrisonerManagementPanelMod.Settings?.templateFilePath;
            if (string.IsNullOrWhiteSpace(configured))
            {
                return DefaultFilePath;
            }

            configured = configured.Trim();
            if (!Path.IsPathRooted(configured))
            {
                configured = Path.Combine(GenFilePaths.ConfigFolderPath, configured);
            }

            // 支持填目录：以分隔符结尾、已存在的目录、或没有扩展名时，视为目录并拼接默认文件名
            bool isDirectory = configured.EndsWith("/")
                               || configured.EndsWith("\\")
                               || Directory.Exists(configured)
                               || string.IsNullOrEmpty(Path.GetExtension(configured));
            return isDirectory ? Path.Combine(configured, DefaultFileName) : configured;
        }
    }

    public static void EnsureLoaded()
    {
        string path = FilePath;
        if (_loaded && path == _loadedPath)
        {
            return;
        }

        _loaded = true;
        _loadedPath = path;
        _templates = new List<SurgeryPolicy>();
        _nextId = 1;

        try
        {
            if (!File.Exists(path))
            {
                return;
            }

            var doc = new XmlDocument();
            doc.Load(path);
            XmlElement root = doc.DocumentElement;
            if (root == null)
            {
                return;
            }

            _nextId = ParseInt(ChildText(root, "nextId"), 1);

            // 缺失时按版本 1 处理（旧文件兼容）
            int dataVersion = ParseInt(ChildText(root, "dataVersion"), 1);
            if (dataVersion < 1)
            {
                dataVersion = 1;
            }

            XmlElement templatesNode = root["templates"];
            if (templatesNode != null)
            {
                foreach (XmlNode node in templatesNode.ChildNodes)
                {
                    if (node.NodeType != XmlNodeType.Element)
                    {
                        continue;
                    }

                    SurgeryPolicy policy = ReadPolicy(node);
                    if (policy != null)
                    {
                        _templates.Add(policy);
                    }
                }
            }

            if (_templates.Count > 0)
            {
                int maxId = _templates.Max(t => t.id);
                if (_nextId <= maxId)
                {
                    _nextId = maxId + 1;
                }
            }
        }
        catch (Exception e)
        {
            Log.Error($"[PrisonerManagementPanel] 读取全局手术方案模板失败: {e}");
            Notify("SurgeryPolicy_Templates_LoadFailed");
            _templates = new List<SurgeryPolicy>();
            _nextId = 1;
        }
    }

    public static IReadOnlyList<SurgeryPolicy> Templates
    {
        get
        {
            EnsureLoaded();
            return _templates;
        }
    }

    // 把本地方案保存为新的全局模板，返回新建的模板
    public static SurgeryPolicy AddFrom(SurgeryPolicy source, string name)
    {
        EnsureLoaded();

        SurgeryPolicy copy = source.Clone();
        copy.id = _nextId++;
        copy.label = string.IsNullOrWhiteSpace(name) ? source.label : name;
        _templates.Add(copy);
        Save();
        return copy;
    }

    // 用本地方案覆盖已有模板, 需要保留模板的 id 与名称
    public static void Overwrite(SurgeryPolicy template, SurgeryPolicy source)
    {
        EnsureLoaded();
        if (template == null || source == null)
        {
            return;
        }

        template.RecipeFilter = source.Clone().RecipeFilter;
        Save();
    }

    public static void Remove(SurgeryPolicy template)
    {
        EnsureLoaded();
        if (template != null && _templates.Remove(template))
        {
            Save();
        }
    }

    public static void Save()
    {
        try
        {
            var doc = new XmlDocument();
            doc.AppendChild(doc.CreateXmlDeclaration("1.0", "utf-8", null));

            XmlElement root = doc.CreateElement("SurgeryTemplates");
            doc.AppendChild(root);

            AppendText(doc, root, "dataVersion", CurrentDataVersion.ToString(CultureInfo.InvariantCulture));
            AppendText(doc, root, "nextId", _nextId.ToString(CultureInfo.InvariantCulture));

            XmlElement templatesEl = doc.CreateElement("templates");
            root.AppendChild(templatesEl);

            foreach (SurgeryPolicy policy in _templates)
            {
                if (policy == null)
                {
                    continue;
                }

                XmlElement templateEl = doc.CreateElement("li");
                templatesEl.AppendChild(templateEl);

                AppendText(doc, templateEl, "id", policy.id.ToString(CultureInfo.InvariantCulture));
                AppendText(doc, templateEl, "label", policy.label ?? string.Empty);

                RecipeFilter filter = policy.RecipeFilter;
                if (filter == null)
                {
                    continue;
                }

                AppendText(doc, templateEl, "applyMode", filter.ApplyMode.ToString());
                AppendText(doc, templateEl, "raceDefName",
                    filter.Race?.defName ?? filter.raceDefName ?? string.Empty);

                XmlElement itemsEl = doc.CreateElement("items");
                templateEl.AppendChild(itemsEl);

                if (filter.AllowedItems == null)
                {
                    continue;
                }

                foreach (RecipeFilterItem item in filter.AllowedItems)
                {
                    if (item == null)
                    {
                        continue;
                    }

                    XmlElement itemEl = doc.CreateElement("li");
                    itemsEl.AppendChild(itemEl);

                    AppendText(doc, itemEl, "recipeDefName",
                        item.Recipe?.defName ?? item.recipeDefName ?? string.Empty);

                    List<string> partDefNames = item.SelectedPartDefNames
                                                ?? item.SelectedPartDefs?.Select(d => d?.defName).ToList();
                    AppendStringList(doc, itemEl, "partDefNames", partDefNames);
                    AppendStringList(doc, itemEl, "partLabels", item.SelectedPartLabels);
                }
            }

            string path = FilePath;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            doc.Save(path);
        }
        catch (Exception e)
        {
            Log.Error($"[PrisonerManagementPanel] 保存全局手术方案模板失败: {e}");
            Notify("SurgeryPolicy_Templates_SaveFailed");
        }
    }

    private static void Notify(string messageKey)
    {
        if (Current.ProgramState == ProgramState.Playing)
        {
            Messages.Message(messageKey.Translate(), MessageTypeDefOf.RejectInput, false);
        }
    }

    private static SurgeryPolicy ReadPolicy(XmlNode node)
    {
        try
        {
            XmlElement nodeEl = node as XmlElement;
            XmlElement filterEl = nodeEl?["recipeFilter"];

            int id = ParseInt(ChildText(node, "id"), 0);
            string label = ChildText(node, "label") ?? string.Empty;
            var policy = new SurgeryPolicy(id, label);

            var filter = new RecipeFilter();
            // 兼容旧 Scribe 格式（<recipeFilter><ApplyMode>/<Race>/<AllowedItems>）
            string applyModeText = ChildText(node, "applyMode") ?? ChildText(filterEl, "ApplyMode");
            filter.ApplyMode = ParseEnum(applyModeText, SurgeryApplyMode.ReplaceAll);
            filter.raceDefName = ChildText(node, "raceDefName") ?? ChildText(filterEl, "Race");
            filter.Race = string.IsNullOrEmpty(filter.raceDefName)
                ? RaceUtils.DefaultRace()
                : DefDatabase<ThingDef>.GetNamedSilentFail(filter.raceDefName);

            XmlElement itemsEl = nodeEl?["items"] ?? filterEl?["AllowedItems"];
            if (itemsEl != null)
            {
                foreach (XmlNode itemNode in itemsEl.ChildNodes)
                {
                    if (itemNode.NodeType != XmlNodeType.Element)
                    {
                        continue;
                    }

                    var item = new RecipeFilterItem();
                    item.recipeDefName = ChildText(itemNode, "recipeDefName") ?? ChildText(itemNode, "Recipe");
                    item.Recipe = string.IsNullOrEmpty(item.recipeDefName)
                        ? null
                        : DefDatabase<RecipeDef>.GetNamedSilentFail(item.recipeDefName);

                    List<string> partDefNames = ReadStringList(itemNode, "partDefNames")
                                                ?? ReadStringList(itemNode, "SelectedPartDefs");
                    List<string> partLabels = ReadStringList(itemNode, "partLabels")
                                              ?? ReadStringList(itemNode, "SelectedPartLabels");
                    List<BodyPartDef> partDefs = partDefNames
                        ?.Select(name => string.IsNullOrEmpty(name)
                            ? null
                            : DefDatabase<BodyPartDef>.GetNamedSilentFail(name))
                        .ToList();
                    item.SetSelectedPartData(partDefs, partDefNames, partLabels);

                    filter.AddItemDirect(item);
                }
            }

            policy.RecipeFilter = filter;
            return policy;
        }
        catch (Exception e)
        {
            Log.Error($"[PrisonerManagementPanel] 读取单个手术方案模板失败: {e}");
            return null;
        }
    }

    private static string ChildText(XmlNode node, string name)
    {
        return (node as XmlElement)?[name]?.InnerText;
    }

    private static int ParseInt(string text, int fallback)
    {
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : fallback;
    }

    private static T ParseEnum<T>(string text, T fallback) where T : struct
    {
        return !string.IsNullOrEmpty(text) && Enum.TryParse(text, out T value) ? value : fallback;
    }

    private static List<string> ReadStringList(XmlNode node, string name)
    {
        XmlElement listEl = (node as XmlElement)?[name];
        if (listEl == null)
        {
            return null;
        }

        var result = new List<string>();
        foreach (XmlNode child in listEl.ChildNodes)
        {
            if (child.NodeType == XmlNodeType.Element)
            {
                result.Add(child.InnerText);
            }
        }

        return result;
    }

    private static void AppendText(XmlDocument doc, XmlElement parent, string name, string text)
    {
        XmlElement el = doc.CreateElement(name);
        el.InnerText = text ?? string.Empty;
        parent.AppendChild(el);
    }

    private static void AppendStringList(XmlDocument doc, XmlElement parent, string name, List<string> values)
    {
        XmlElement el = doc.CreateElement(name);
        parent.AppendChild(el);
        if (values == null)
        {
            return;
        }

        foreach (string value in values)
        {
            XmlElement itemEl = doc.CreateElement("li");
            itemEl.InnerText = value ?? string.Empty;
            el.AppendChild(itemEl);
        }
    }
}
