using Godot;
using System;
using System.Reflection;

namespace ArFactory;

[AttributeUsage(AttributeTargets.Field)]
public sealed class NodePathAttribute(string path) : Attribute
{
    public string Path = path;
}

public static class NodeExtensions
{
	public static void BindNodesUsingReflection(this Node root)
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
}
