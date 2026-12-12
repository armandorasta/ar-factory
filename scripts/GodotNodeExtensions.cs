using Godot;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ArFactory;

[AttributeUsage(AttributeTargets.Field)]
public sealed class NodePathAttribute(string path) : Attribute
{
    public string Path = path;
}

public static class GodotNodeExtensions
{
	public static void BindNodesUsingReflection(this Godot.Node root)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (var field in root.GetType().GetFields(flags))
		{
            if (field.GetCustomAttribute<NodePathAttribute>() is { } attr)
			{
                field.SetValue(root, root.GetNode(attr.Path));
			}
		}
    }

    public static IEnumerable<TNode> GetChildrenOfType<TNode>(this Godot.Node node, bool bInlcudeInternal = false) 
        where TNode : Godot.Node
    {
        return node.GetChildren(includeInternal: bInlcudeInternal)
            .Where(ch => ch is TNode)
            .Select(ch => (ch as TNode)!);
    }
}
