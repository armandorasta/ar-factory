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
	public static void BindNodesUsingReflection(this Godot.Node node)
	{
		const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		foreach (var field in node.GetType().GetFields(flags))
		{
			if (field.GetCustomAttribute<NodePathAttribute>() is { } attr)
			{
				field.SetValue(node, node.GetNode(attr.Path));
			}
		}
	}

	public static void RemoveAllChildren(this Godot.Node node, bool includeInternal = false)
	{
		foreach (var ch in node.GetChildren(includeInternal: includeInternal))
		{
			node.RemoveChild(ch);
			ch.QueueFree();
		}
	}
}
