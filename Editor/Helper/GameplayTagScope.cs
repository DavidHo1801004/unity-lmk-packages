using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

using UnityEditor;
using UnityEngine;

using LMK.Runtime.GameplayTags;

namespace LMK.Editor.GameplayTags
{
    /// <summary>
    /// The tags a field accepts, from its <see cref="GameplayTagFilterAttribute"/>: some paths and their descendants,
    /// in any registry.
    /// </summary>
    internal sealed class GameplayTagScope
    {
        private readonly string[] paths;

        private GameplayTagScope(string[] _Paths) => paths = _Paths;

        /// <summary>
        /// The scope of a field, or <see langword="null"/> when it accepts every tag.
        /// </summary>
        public static GameplayTagScope Of(FieldInfo _Field)
            => Create(_Field?.GetCustomAttribute<GameplayTagFilterAttribute>()?.Paths);

        /// <summary>
        /// A scope of some paths, or <see langword="null"/> when there are none.
        /// </summary>
        public static GameplayTagScope Create(IEnumerable<string> _Paths)
        {
            var paths = _Paths?
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Select(e => e.Trim())
                .Distinct()
                .ToArray();

            return paths == null || paths.Length == 0 ? null : new GameplayTagScope(paths);
        }



        /// <summary>
        /// Whether a tag path is one of the scope's paths, or a descendant of one.
        /// </summary>
        public bool Contains(string _Path) => paths.Any(e => TagPath.IsSameOrChildOf(_Path, e));

        /// <summary>
        /// Whether a node can be selected: a tag of the scope, not a registry header.
        /// </summary>
        public bool Contains(GameplayTagNode _Node) => !_Node.IsRegistryHeader && !_Node.IsRoot && Contains(_Node.FullTag);

        /// <summary>
        /// Whether a node is in the scope, or leads to a tag that is.
        /// </summary>
        public bool IsShown(GameplayTagNode _Node)
            => Contains(_Node) || paths.Any(e => Exists(_Node, e));

        /// <summary>
        /// The scope's paths that no registry has a tag for.
        /// </summary>
        public List<string> FindUnknownPaths(GameplayTagNode _Root) => paths.Where(e => !Exists(_Root, e)).ToList();

        /// <summary>
        /// Whether any of the scope's paths is a tag.
        /// </summary>
        public bool HasKnownPath(GameplayTagNode _Root) => paths.Any(e => Exists(_Root, e));

        // Whether _Node or a descendant is the tag at _Path. Only follows the branch leading to it.
        private static bool Exists(GameplayTagNode _Node, string _Path)
        {
            bool isTag = !_Node.IsRoot && !_Node.IsRegistryHeader;
            if (isTag && _Node.FullTag == _Path) return true;
            if (isTag && !TagPath.IsChildOf(_Path, _Node.FullTag)) return false;

            return _Node.Children.Any(e => Exists(e, _Path));
        }



        /// <summary>
        /// What is wrong with a field of this scope: paths that don't exist, and assigned tags outside the scope.
        /// <see langword="null"/> when nothing is. Tags that don't resolve are left to the field's own display.
        /// </summary>
        public string GetWarning(GameplayTagNode _Root, IEnumerable<GameplayTag> _Assigned)
        {
            var unknown = FindUnknownPaths(_Root);
            bool unrestricted = unknown.Count == paths.Length;

            var outside = unrestricted
                ? new List<string>()
                : _Assigned.Where(e => e.IsLive && !Contains(e.Path)).Select(e => e.Path).Distinct().ToList();

            if (unknown.Count == 0 && outside.Count == 0) return null;

            var message = new StringBuilder();
            if (outside.Count > 0)
                message.Append("Outside this field's tag filter (").Append(string.Join(", ", paths)).Append("): ")
                       .Append(string.Join(", ", outside));

            if (unknown.Count > 0)
            {
                if (message.Length > 0) message.Append('\n');
                message.Append("This field's tag filter names tags that don't exist: ").Append(string.Join(", ", unknown));
                if (unrestricted)
                    message.Append("\nNone of its tags exist, so the picker shows every tag.");
            }

            return message.ToString();
        }

        /// <summary>
        /// The tags assigned at a property path, in every target.
        /// </summary>
        /// <param name="_IsContainer"> Whether the path points to a <see cref="GameplayTagContainer"/>, or to a single <see cref="GameplayTag"/>. </param>
        public static List<GameplayTag> ReadAssigned(IEnumerable<Object> _Targets, string _PropertyPath, bool _IsContainer)
        {
            var result = new List<GameplayTag>();
            foreach (var target in _Targets)
            {
                if (target == null) continue;

                if (_IsContainer)
                {
                    result.AddRange(GameplayTagDrawerHelper.ReadAssigned(target, _PropertyPath));
                    continue;
                }

                using var serializedObject = new SerializedObject(target);
                var property = serializedObject.FindProperty(_PropertyPath);
                if (property != null)
                    result.Add(GameplayTagDrawerHelper.Read(property));
            }

            return result;
        }
    }
}
