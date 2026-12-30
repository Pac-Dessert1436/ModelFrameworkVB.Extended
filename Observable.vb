Imports System.Collections.Concurrent
Imports System.ComponentModel
Imports System.Runtime.CompilerServices

''' <summary>
''' Delegate for property change watchers.
''' </summary>
''' <param name="propertyName">The name of the property that changed.</param>
''' <param name="oldValue">The previous value of the property.</param>
''' <param name="newValue">The new value of the property.</param>
Public Delegate Sub Watcher(propertyName As String, oldValue As Object, newValue As Object)

''' <summary>
''' Observable wrapper class that implements property change notifications and watchers.
''' </summary>
''' <typeparam name="T">The type of the object being observed (must be a class).</typeparam>
Public Class Observable(Of T As Class)
    Implements INotifyPropertyChanged

    Private ReadOnly _original As T
    Private ReadOnly _propertyWatchers As New ConcurrentDictionary(Of String, List(Of Watcher))
    'Private ReadOnly _nestedObservables As New ConcurrentDictionary(Of String, Object)

    ''' <summary>
    ''' Event that fires when a property value changes.
    ''' </summary>
    Public Event PropertyChanged _
        As PropertyChangedEventHandler Implements INotifyPropertyChanged.PropertyChanged

    ''' <summary>
    ''' Initializes a new instance of the Observable class.
    ''' </summary>
    ''' <param name="original">The original object to observe.</param>
    Public Sub New(original As T)
        _original = original
        If TypeOf original Is INotifyPropertyChanged Then
            Dim inpc = DirectCast(original, INotifyPropertyChanged)
            AddHandler inpc.PropertyChanged, AddressOf OnOriginalPropertyChanged
        End If
    End Sub

    Private Sub OnOriginalPropertyChanged(sender As Object, e As PropertyChangedEventArgs)
        RaiseEvent PropertyChanged(Me, e)
    End Sub

    ''' <summary>
    ''' Watches a specific property path for changes.
    ''' </summary>
    ''' <param name="path">The property path to watch.</param>
    ''' <param name="callback">The callback to execute when the property changes.</param>
    ''' <returns>An action that can be called to stop watching the property.</returns>
    Public Function Watch(path As String, callback As Watcher) As Action
        ArgumentNullException.ThrowIfNull(path)
        ArgumentNullException.ThrowIfNull(callback)

        Dim watchers As List(Of Watcher) = Nothing
        SyncLock _propertyWatchers
            If Not _propertyWatchers.TryGetValue(path, watchers) Then
                watchers = New List(Of Watcher)
                _propertyWatchers(path) = watchers
            End If
            watchers.Add(callback)
        End SyncLock

        Return Sub() Unwatch(path, callback)
    End Function

    Private Sub Unwatch(path As String, callback As Watcher)
        SyncLock _propertyWatchers
            Dim watchers As List(Of Watcher) = Nothing
            If _propertyWatchers.TryGetValue(path, watchers) Then
                watchers.Remove(callback)
                If watchers.Count = 0 Then _propertyWatchers.TryRemove(path, Nothing)
            End If
        End SyncLock
    End Sub

    ''' <summary>
    ''' Sets the value of a property and triggers change notifications.
    ''' </summary>
    ''' <typeparam name="TValue">The type of the property value.</typeparam>
    ''' <param name="propertyName">The name of the property to set.</param>
    ''' <param name="newValue">The new value to set.</param>
    Public Sub SetValue(Of TValue)(propertyName As String, newValue As TValue)
        Dim oldValue As Object
        Dim propertyInfo = _original.GetType().GetProperty(propertyName)
        If propertyInfo IsNot Nothing Then
            oldValue = propertyInfo.GetValue(_original)
            If Not Object.Equals(oldValue, newValue) Then
                propertyInfo.SetValue(_original, newValue)
                OnPropertyChanged(propertyName)
                TriggerWatchers(propertyName, oldValue, newValue)
            End If
        End If
    End Sub

    ''' <summary>
    ''' Gets the value of a property.
    ''' </summary>
    ''' <typeparam name="TValue">The type of the property value.</typeparam>
    ''' <param name="propertyName">The name of the property to get.</param>
    ''' <returns>The value of the property.</returns>
    Public Function GetValue(Of TValue)(propertyName As String) As TValue
        Dim propertyInfo = _original.GetType().GetProperty(propertyName)
        If propertyInfo IsNot Nothing Then Return CType(propertyInfo.GetValue(_original), TValue)
        Return Nothing
    End Function

    Private Sub OnPropertyChanged(<CallerMemberName> Optional propertyName As String = "")
        RaiseEvent PropertyChanged(Me, New PropertyChangedEventArgs(propertyName))
    End Sub

    Private Sub TriggerWatchers(propertyName As String, oldValue As Object, newValue As Object)
        Dim watchers As List(Of Watcher) = Nothing

        Dim watchersCopy As New List(Of Watcher)
        SyncLock _propertyWatchers
            If _propertyWatchers.TryGetValue(propertyName, watchers) Then
                watchersCopy.AddRange(watchers)
            End If
        End SyncLock

        For Each watcher In watchersCopy
            watcher.Invoke(propertyName, oldValue, newValue)
        Next
    End Sub

    ''' <summary>
    ''' Gets the original object being observed.
    ''' </summary>
    Public ReadOnly Property Original As T
        Get
            Return _original
        End Get
    End Property
End Class

''' <summary>
''' Extension methods for observable functionality.
''' </summary>
Public Module ObservableExtensions
    ''' <summary>
    ''' Creates an observable wrapper for the target object.
    ''' </summary>
    ''' <typeparam name="T">The type of the target object (must be a class).</typeparam>
    ''' <param name="target">The object to observe.</param>
    ''' <returns>An observable wrapper for the target object.</returns>
    <Extension>
    Public Function Observe(Of T As Class)(target As T) As Observable(Of T)
        Return New Observable(Of T)(target)
    End Function

    ''' <summary>
    ''' Watches all properties of the target object for changes.
    ''' </summary>
    ''' <typeparam name="T">The type of the target object (must be a class).</typeparam>
    ''' <param name="target">The object to watch.</param>
    ''' <param name="callback">The callback to execute when any property changes.</param>
    ''' <returns>An action that can be called to stop watching the properties.</returns>
    <Extension>
    Public Function Watch(Of T As Class)(target As T, callback As Watcher) As Action
        Dim observable = Observe(target)
        Return observable.Watch("*", callback)
    End Function
End Module