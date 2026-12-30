# ModelFrameworkVB.Extended

An extended model framework for VB.NET applications with enterprise-level features, providing a comprehensive set of tools for building enterprise applications in VB.NET, including message events, IoC container, and transaction models.

This package (current version 1.1.0) combines the functionality of these two VB.NET frameworks:
- [ModelFrameworkVB](https://github.com/Pac-Dessert1436/ModelFrameworkVB)
- [MessageEventFrameworkVB](https://github.com/Pac-Dessert1436/MessageEventFrameworkVB)

> **Note**: This package requires [.NET SDK 10.0](https://dotnet.microsoft.com/download/dotnet-sdk/10.0) or higher.

## Installation

### Package Manager Console
```powershell
Install-Package ModelFrameworkVB.Extended
```

### .NET CLI
```bash
dotnet add package ModelFrameworkVB.Extended
```

## Features

- **Message Events System**: Integrated message routing and event handling
- **Subscription Lifecycle**: `Subscribe` returns an action that unsubscribes one handler safely
- **IoC Container**: Dependency injection container with named namespaces and explicit unregistration
- **Transaction Models**: Support for transactional operations
- **Observable Patterns**: Null-safe property change notifications and independent watcher cancellation
- **Delayed Events**: Cancellable delayed callbacks with callback exception isolation
- **Cross-language Support**: Compatible with C# and F# applications

## Quick Start

```vb
Imports ModelFrameworkVB.Extended
Imports ModelFrameworkVB.Extended.MessageEvents

' Use the framework components in your application
Dim unsubscribe = MessageRouter.Instance.Subscribe("orders.updated", _
    Sub(content) Console.WriteLine(content))
' Later: unsubscribe()

Dim container = IoCContainer.GetContainer("application")
container.RegisterValue(Of String)("configured")
Dim configured As String = Nothing
If container.TryResolve(Of String)(configured) Then
    Console.WriteLine(configured)
End If
```