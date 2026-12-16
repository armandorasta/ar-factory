using Godot;
using System;

namespace ArFactory;

public class CriticalException(string message) : Exception(message)
{
}
