Imports System.Collections.Concurrent
Imports System.Runtime.CompilerServices

''' <summary>
''' Inversion of Control (IoC) container for dependency injection with namespace support.
''' </summary>
Public Class IoCContainer
    Private Shared ReadOnly _containers As New ConcurrentDictionary(Of String, IoCContainer)
    Private ReadOnly _ctorRegistry As New ConcurrentDictionary(Of Type, Func(Of Object))
    Private ReadOnly _valueRegistry As New ConcurrentDictionary(Of Type, Object)
    Private ReadOnly _namespace As String

    ''' <summary>
    ''' Initializes a new instance of the IoCContainer class with an optional namespace.
    ''' </summary>
    ''' <param name="nsp">Optional namespace for container isolation.</param>
    Public Sub New(Optional nsp As String = "")
        _namespace = nsp
    End Sub

    ''' <summary>
    ''' Gets or creates an IoC container instance for the specified namespace.
    ''' </summary>
    ''' <param name="nsp">Optional namespace for container isolation.</param>
    ''' <returns>The IoC container instance for the specified namespace.</returns>
    Public Shared Function GetContainer(Optional nsp As String = "") As IoCContainer
        Return _containers.GetOrAdd(nsp, Function(ns) New IoCContainer(ns))
    End Function

    ''' <summary>
    ''' Registers a type with a parameterless constructor for dependency injection.
    ''' </summary>
    ''' <typeparam name="T">The type to register (must have parameterless constructor).</typeparam>
    Public Sub RegisterConstructor(Of T As New)()
        _ctorRegistry(GetType(T)) = Function() New T()
    End Sub

    ''' <summary>
    ''' Registers a type with a custom factory function for dependency injection.
    ''' </summary>
    ''' <typeparam name="T">The type to register.</typeparam>
    ''' <param name="factory">Factory function that creates instances of the type.</param>
    Public Sub RegisterConstructor(Of T)(factory As Func(Of T))
        _ctorRegistry(GetType(T)) = Function() factory()
    End Sub

    ''' <summary>
    ''' Registers a singleton value for dependency injection.
    ''' </summary>
    ''' <typeparam name="T">The type of the value.</typeparam>
    ''' <param name="value">The singleton instance to register.</param>
    Public Sub RegisterValue(Of T)(value As T)
        _valueRegistry(GetType(T)) = value
    End Sub

    ''' <summary>
    ''' Resolves an instance of the specified type from the container.
    ''' </summary>
    ''' <typeparam name="T">The type to resolve.</typeparam>
    ''' <returns>An instance of the specified type.</returns>
    ''' <exception cref="InvalidOperationException">Thrown when the type is not registered.</exception>
    Public Function Resolve(Of T)() As T
        Dim type As Type = GetType(T), obj As Object = Nothing, func As Func(Of Object) = Nothing

        If _valueRegistry.TryGetValue(type, obj) Then Return CType(obj, T)
        If _ctorRegistry.TryGetValue(type, func) Then Return CType(func(), T)

        Throw New InvalidOperationException(
            $"Type {type.Name} is not registered in namespace '{_namespace}'")
    End Function

    ''' <summary>
    ''' Attempts to resolve an instance of the specified type without throwing exceptions.
    ''' </summary>
    ''' <typeparam name="T">The type to resolve.</typeparam>
    ''' <param name="result">Output parameter containing the resolved instance if successful.</param>
    ''' <returns>True if resolution was successful, false otherwise.</returns>
    Public Function TryResolve(Of T)(Optional ByRef result As T = Nothing) As Boolean
        Dim type As Type = GetType(T)
        Dim obj As Object = Nothing
        Dim func As Func(Of Object) = Nothing

        If _valueRegistry.TryGetValue(type, obj) Then
            result = CType(obj, T)
            Return True
        End If

        If _ctorRegistry.TryGetValue(type, func) Then
            result = CType(func(), T)
            Return True
        End If

        result = Nothing
        Return False
    End Function

    ''' <summary>
    ''' Checks if a type is registered in the container.
    ''' </summary>
    ''' <typeparam name="T">The type to check.</typeparam>
    ''' <returns>True if the type is registered, false otherwise.</returns>
    Public Function IsRegistered(Of T)() As Boolean
        Return _ctorRegistry.ContainsKey(GetType(T)) OrElse _valueRegistry.ContainsKey(GetType(T))
    End Function

    ''' <summary>
    ''' Clears all registrations from the current container instance.
    ''' </summary>
    Public Sub Clear()
        _ctorRegistry.Clear()
        _valueRegistry.Clear()
    End Sub

    ''' <summary>
    ''' Removes a constructor or singleton registration for the specified type.
    ''' </summary>
    ''' <typeparam name="T">The type to unregister.</typeparam>
    ''' <returns>True if a registration was removed.</returns>
    Public Function Unregister(Of T)() As Boolean
        Dim type As Type = GetType(T)
        Dim ctorRemoved As Boolean = _ctorRegistry.TryRemove(type, Nothing)
        Dim valueRemoved As Boolean = _valueRegistry.TryRemove(type, Nothing)
        Return ctorRemoved OrElse valueRemoved
    End Function

    ''' <summary>
    ''' Clears all containers for the specified namespace.
    ''' </summary>
    ''' <param name="nsp">The namespace to clear.</param>
    Public Shared Sub ClearNamespace(nsp As String)
        With _containers
            If .TryGetValue(nsp, Nothing) Then .TryRemove(nsp, Nothing)
        End With
    End Sub
End Class

''' <summary>
''' Extension methods for IoC container functionality.
''' </summary>
Public Module IoCExtensions
    ''' <summary>
    ''' Injects a dependency using the default container.
    ''' </summary>
    ''' <typeparam name="T">The type to inject.</typeparam>
    ''' <param name="source">The source object (used for extension method syntax).</param>
    ''' <param name="propertyName">The name of the property being injected (automatically populated).</param>
    ''' <returns>The resolved dependency instance, or Nothing if not registered.</returns>
    <Extension>
    Public Function Inject(Of T)(source As Object, <CallerMemberName> Optional propertyName As String = "") As T
        With IoCContainer.GetContainer()
            If .IsRegistered(Of T)() Then Return .Resolve(Of T)()
        End With
        Return Nothing
    End Function

    ''' <summary>
    ''' Injects a dependency using a specific namespace container.
    ''' </summary>
    ''' <typeparam name="T">The type to inject.</typeparam>
    ''' <param name="source">The source object (used for extension method syntax).</param>
    ''' <param name="nsp">The namespace to use for resolution.</param>
    ''' <param name="propertyName">The name of the property being injected (automatically populated).</param>
    ''' <returns>The resolved dependency instance, or Nothing if not registered.</returns>
    <Extension>
    Public Function Inject(Of T)(source As Object, nsp As String, <CallerMemberName> Optional propertyName As String = "") As T
        With IoCContainer.GetContainer(nsp)
            If .IsRegistered(Of T)() Then Return .Resolve(Of T)()
        End With
        Return Nothing
    End Function
End Module

''' <summary>
''' Attribute for marking properties or fields that should be injected by the IoC container.
''' </summary>
<AttributeUsage(AttributeTargets.Property Or AttributeTargets.Field)>
Public Class InjectAttribute
    Inherits Attribute

    ''' <summary>
    ''' Gets or sets the namespace for dependency resolution.
    ''' </summary>
    Public Property [Namespace] As String = ""

    ''' <summary>
    ''' Initializes a new instance of the InjectAttribute class.
    ''' </summary>
    ''' <param name="namespace">Optional namespace for dependency resolution.</param>
    Public Sub New(Optional [namespace] As String = "")
        Me.Namespace = [namespace]
    End Sub
End Class

''' <summary>
''' Base class for objects that support property injection.
''' </summary>
Public MustInherit Class InjectableBase
    ''' <summary>
    ''' Gets an injected value for the specified property.
    ''' </summary>
    ''' <typeparam name="T">The type of the injected value.</typeparam>
    ''' <param name="propertyName">The name of the property (automatically populated).</param>
    ''' <returns>The injected value.</returns>
    Protected Function GetInjectedValue(Of T)(<CallerMemberName> Optional propertyName As String = "") As T
        Dim prop = [GetType]().GetProperty(propertyName)
        If prop IsNot Nothing Then
            Dim attr = prop.GetCustomAttributes(GetType(InjectAttribute), False).FirstOrDefault()
            If attr IsNot Nothing Then
                With DirectCast(attr, InjectAttribute)
                    If Not String.IsNullOrEmpty(.Namespace) Then Return Inject(Of T)(.Namespace, propertyName)
                End With
            End If
        End If
        Return Inject(Of T)(propertyName)
    End Function
End Class