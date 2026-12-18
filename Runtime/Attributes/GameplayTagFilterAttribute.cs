using System;
using System.Collections.Generic;

namespace LMK.Runtime.GameplayTags
{
    /// <summary>
    /// Limit the tags the Inspector's picker offers for a <see cref="GameplayTag"/> or <see cref="GameplayTagContainer"/>
    /// field, or a list of them, to some tags and their descendants.
    /// </summary>
    /// <remarks>
    /// <c>[GameplayTagFilter("Ability.Cooldown", "Status")]</c> offers "Status" and "Status.Stun", not "StatusEffect".
    /// Paths are case-sensitive, and apply to every registry. <br/>
    /// Editor only: code can still assign any tag, and a tag already assigned outside the filter is kept, with a warning
    /// on the field. Paths are text, so they don't follow renamed tags: the field warns about a path that doesn't exist.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class GameplayTagFilterAttribute : Attribute
    {
        /// <summary>
        /// Paths of the tags offered, with their descendants. Without any, every tag is offered.
        /// </summary>
        public IReadOnlyList<string> Paths { get; }

        /// <param name="_Paths"> Tag paths, e.g. "Ability.Cooldown". </param>
        public GameplayTagFilterAttribute(params string[] _Paths)
        {
            Paths = _Paths ?? Array.Empty<string>();
        }
    }
}
