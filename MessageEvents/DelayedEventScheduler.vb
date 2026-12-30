Imports System.Threading

''' <summary>
''' Thread-safe singleton class for delayed event scheduling, using fire-and-forget approach.
''' </summary>
Public NotInheritable Class DelayedEventScheduler

    Private Shared ReadOnly _instance As New Lazy(Of DelayedEventScheduler)(
        Function() New DelayedEventScheduler, LazyThreadSafetyMode.ExecutionAndPublication
    )

    ''' <summary>
    ''' Gets the singleton instance of the <see cref="DelayedEventScheduler"/>.
    ''' </summary>
    Public Shared ReadOnly Property Instance As DelayedEventScheduler
        Get
            Return _instance.Value
        End Get
    End Property

    Private Sub New()
    End Sub

#Region "Instance members"
    ''' <summary>
    ''' Collection of delayed events, using Dictionary for fast lookup by event ID.
    ''' </summary>
    Private ReadOnly _delayedEvents As New Dictionary(Of String, Timer)
    ''' <summary>
    ''' Lock object for thread-safe access to the _delayedEvents collection.
    ''' </summary>
    Private ReadOnly _lock As New Object
#End Region

    ''' <summary>
    ''' Schedules a delayed event with the specified ID, callback, and delay.
    ''' </summary>
    ''' <param name="id">The unique identifier for the event.</param>
    ''' <param name="callback">The action to be invoked when the event is raised.</param>
    ''' <param name="delayMillisec">The delay in milliseconds before the event is raised.</param>
    ''' <returns>An action that cancels this delayed event.</returns>
    Public Function ScheduleDelayedEvent(id As String, callback As Action, delayMillisec As Integer) As Action
        ArgumentException.ThrowIfNullOrWhiteSpace(id, NameOf(id))
        ArgumentNullException.ThrowIfNull(callback, NameOf(callback))
        ArgumentOutOfRangeException.ThrowIfLessThan(delayMillisec, 0, NameOf(delayMillisec))

        SyncLock _lock
            Dim value As Timer = Nothing
            If _delayedEvents.TryGetValue(id, value) Then
                value.Change(delayMillisec, Timeout.Infinite)
            Else
                value = New Timer(
                    Sub(state)
                        SyncLock _lock
                            _delayedEvents.Remove(id)
                        End SyncLock
                        Try
                            callback.Invoke()
                        Catch ex As Exception
                            Debug.WriteLine($"[{[GetType]()}] Error processing delayed event {id}: {ex.Message}")
                        Finally
                            value.Dispose()
                        End Try
                    End Sub, Nothing, delayMillisec, Timeout.Infinite)
                _delayedEvents(id) = value
            End If
        End SyncLock

        Return Sub() CancelDelayedEvent(id)
    End Function

    ''' <summary>
    ''' Cancels a previously scheduled delayed event with the specified ID.
    ''' </summary>
    ''' <param name="id">The unique identifier for the event to cancel.</param>
    Public Sub CancelDelayedEvent(id As String)
        SyncLock _lock
            Dim value As Timer = Nothing
            If _delayedEvents.TryGetValue(id, value) Then
                value.Change(Timeout.Infinite, Timeout.Infinite)
                _delayedEvents.Remove(id)
            End If
        End SyncLock
    End Sub

    ''' <summary>
    ''' Raises a previously scheduled delayed event with the specified ID.
    ''' </summary>
    ''' <param name="id">The unique identifier for the event to raise.</param>
    Public Sub RaiseDelayedEvent(id As String)
        SyncLock _lock
            Dim value As Timer = Nothing
            If _delayedEvents.TryGetValue(id, value) Then
                value.Change(Timeout.Infinite, Timeout.Infinite)
                _delayedEvents.Remove(id)
            End If
        End SyncLock
    End Sub

    ''' <summary>
    ''' Gets the number of pending delayed events.
    ''' </summary>
    Public ReadOnly Property PendingEventCount As Integer
        Get
            SyncLock _lock
                Return _delayedEvents.Count
            End SyncLock
        End Get
    End Property

    ''' <summary>
    ''' Clears all pending delayed events.
    ''' </summary>
    Public Sub ClearAllDelayedEvents()
        SyncLock _lock
            For Each value In _delayedEvents.Values
                value.Change(Timeout.Infinite, Timeout.Infinite)
            Next
            _delayedEvents.Clear()
        End SyncLock
    End Sub
End Class