Imports System.Collections.Concurrent
Imports System.Runtime.CompilerServices

''' <summary>
''' Provider class for managing instances with weak references and finalization callbacks.
''' </summary>
''' <typeparam name="T">The type of instances to manage (must be a class).</typeparam>
Public Class Provider(Of T As Class)
    Private Shared ReadOnly _instances As New ConcurrentDictionary(Of String, WeakReference(Of T))
    Private Shared ReadOnly _finalizationCallbacks As New ConcurrentDictionary(Of T, List(Of Action))

    ''' <summary>
    ''' Gets or creates an instance of the specified type using the caller's method name as key.
    ''' </summary>
    ''' <param name="key">The key for the instance (automatically populated with method name).</param>
    ''' <returns>An instance of the specified type.</returns>
    Public Function GetInstance(<CallerMemberName> Optional key As String = "") As T
        Dim weakRef As WeakReference(Of T) = Nothing

        If _instances.TryGetValue(key, weakRef) Then
            If weakRef IsNot Nothing AndAlso weakRef.TryGetTarget(Nothing) Then
                Dim target As T = Nothing
                If weakRef.TryGetTarget(target) Then Return target
            End If
        End If

        Dim instance As T = Activator.CreateInstance(Of T)()
        _instances(key) = New WeakReference(Of T)(instance)
        Return instance
    End Function

    ''' <summary>
    ''' Gets an existing instance or creates a new one using the specified factory function.
    ''' </summary>
    ''' <param name="key">The key for the instance.</param>
    ''' <param name="factory">The factory function to create a new instance.</param>
    ''' <returns>An instance of the specified type.</returns>
    Public Function GetOrCreate(key As String, factory As Func(Of T)) As T
        Dim weakRef As WeakReference(Of T) = Nothing

        If _instances.TryGetValue(key, weakRef) Then
            Dim target As T = Nothing
            If weakRef IsNot Nothing AndAlso weakRef.TryGetTarget(target) Then
                Return target
            End If
        End If

        Dim instance As T = factory()
        _instances(key) = New WeakReference(Of T)(instance)
        Return instance
    End Function

    ''' <summary>
    ''' Registers a callback to be executed when an instance is finalized.
    ''' </summary>
    ''' <param name="instance">The instance to register the callback for.</param>
    ''' <param name="callback">The callback action to execute.</param>
    Public Sub RegisterFinalizationCallback(instance As T, callback As Action)
        Dim value As List(Of Action) = Nothing

        If Not _finalizationCallbacks.TryGetValue(instance, value) Then
            value = New List(Of Action)()
            _finalizationCallbacks(instance) = value
        End If

        value.Add(callback)
    End Sub

    ''' <summary>
    ''' Unregisters a finalization callback for an instance.
    ''' </summary>
    ''' <param name="instance">The instance to unregister the callback from.</param>
    ''' <param name="callback">The callback action to remove.</param>
    Public Sub UnregisterFinalizationCallback(instance As T, callback As Action)
        Dim value As List(Of Action) = Nothing

        If _finalizationCallbacks.TryGetValue(instance, value) Then
            value.Remove(callback)
        End If
    End Sub

    ''' <summary>
    ''' Clears all instances and callbacks from the provider.
    ''' </summary>
    Public Sub Clear()
        _instances.Clear()
        _finalizationCallbacks.Clear()
    End Sub

    ''' <summary>
    ''' Gets a new provider instance for the specified type.
    ''' </summary>
    ''' <returns>A new provider instance.</returns>
    Public Shared Function GetProvider() As Provider(Of T)
        Return New Provider(Of T)()
    End Function
End Class

''' <summary>
''' Extension methods for provider functionality.
''' </summary>
Public Module ProviderExtensions
    ''' <summary>
    ''' Creates a provider function for the specified type.
    ''' </summary>
    ''' <typeparam name="T">The type to provide (must be a class).</typeparam>
    ''' <returns>A function that provides instances of the specified type.</returns>
    Public Function Provide(Of T As Class)() As Func(Of T)
        Return Function() Provider(Of T).GetProvider().GetInstance()
    End Function

    ''' <summary>
    ''' Creates a provider function for the specified type with a specific key.
    ''' </summary>
    ''' <typeparam name="T">The type to provide (must be a class).</typeparam>
    ''' <param name="key">The key for the instance.</param>
    ''' <returns>A function that provides instances of the specified type.</returns>
    Public Function Provide(Of T As Class)(key As String) As Func(Of T)
        Return Function() Provider(Of T).GetProvider().GetInstance(key)
    End Function

    ''' <summary>
    ''' Creates a provider function using a custom factory.
    ''' </summary>
    ''' <typeparam name="T">The type to provide (must be a class).</typeparam>
    ''' <param name="factory">The factory function to create instances.</param>
    ''' <returns>A function that provides instances using the specified factory.</returns>
    Public Function Provide(Of T As Class)(factory As Func(Of T)) As Func(Of T)
        Return Function() New NonGenericProvider(Of T)().GetOrCreate(Guid.NewGuid().ToString(), factory)
    End Function
End Module

''' <summary>
''' Non-generic provider class for managing instances with weak references.
''' </summary>
''' <typeparam name="T">The type of instances to manage (must be a class).</typeparam>
Public Class NonGenericProvider(Of T As Class)
    Private ReadOnly _instances As New ConcurrentDictionary(Of String, WeakReference(Of T))
    Private ReadOnly _finalizationCallbacks As New ConcurrentDictionary(Of T, List(Of Action))

    ''' <summary>
    ''' Gets an existing instance or creates a new one using the specified factory function.
    ''' </summary>
    ''' <param name="key">The key for the instance.</param>
    ''' <param name="factory">The factory function to create a new instance.</param>
    ''' <returns>An instance of the specified type.</returns>
    Public Function GetOrCreate(key As String, factory As Func(Of T)) As T
        Dim weakRef As WeakReference(Of T) = Nothing

        If _instances.TryGetValue(key, weakRef) Then
            Dim target As T = Nothing
            If weakRef IsNot Nothing AndAlso weakRef.TryGetTarget(target) Then
                Return target
            End If
        End If

        Dim instance As T = factory()
        _instances(key) = New WeakReference(Of T)(instance)
        Return instance
    End Function

    Public Sub RegisterFinalizationCallback(instance As T, callback As Action)
        Dim value As List(Of Action) = Nothing

        If Not _finalizationCallbacks.TryGetValue(instance, value) Then
            value = New List(Of Action)()
            _finalizationCallbacks(instance) = value
        End If

        value.Add(callback)
    End Sub

    Public Sub UnregisterFinalizationCallback(instance As T, callback As Action)
        Dim value As List(Of Action) = Nothing

        If _finalizationCallbacks.TryGetValue(instance, value) Then
            value.Remove(callback)
        End If
    End Sub

    Public Sub Clear()
        _instances.Clear()
        _finalizationCallbacks.Clear()
    End Sub
End Class