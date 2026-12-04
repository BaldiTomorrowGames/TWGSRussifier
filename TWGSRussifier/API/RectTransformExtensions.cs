using System.Text;
using UnityEngine;

namespace TWGSRussifier.API
{
    public static class RectTransformExtensions
    {
        public static Transform? FindTransform(this Transform parent, string path)
        {
            var children = parent.GetComponentsInChildren<Transform>(true);
            foreach (var child in children)
            {
                if (child == parent) continue;
                if (GetPath(parent, child) == path)
                {
                    return child;
                }
            }
            return null;
        }

        private static string GetPath(Transform parent, Transform target)
        {
            if (target == null || parent == null || target == parent) return "";

            StringBuilder pathBuilder = new StringBuilder();
            Transform current = target;
            while (current != null && current != parent)
            {
                if (pathBuilder.Length > 0)
                    pathBuilder.Insert(0, "/");
                pathBuilder.Insert(0, current.name);
                current = current.parent;
            }

            return (current == parent) ? pathBuilder.ToString() : "";
        }
    }
}
