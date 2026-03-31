Imports System.Threading

''' <summary>
''' Thread-safe singleton class to schedule and manage periodic events.
''' Supports event identification, exception handling, fine-grained event management, and 
''' rigorous resource release.
''' </summary>
<DebuggerDisplay("Running: {IsRunning}, EventCount: {EventCount}")>
Public NotInheritable Class PeriodicEventScheduler
    
    Private Shared ReadOnly _instance As New Lazy(Of PeriodicEventScheduler)(
        Function() New PeriodicEventScheduler, LazyThreadSafetyMode.ExecutionAndPublication
    )

    ''' <summary>
    ''' Encapsulates core information for periodic events, including identification, 
    ''' status, cancellation token, and timer.
    ''' </summary>
    Private Class PeriodicEvent
        Public Property Id As String
        Public Property Callback As Action
        Public Property PeriodMillisec As Integer
        Private Property Timer As Timer
        Public Property IsPaused As Boolean = False
        Private Property Cts As CancellationTokenSource

        Public Sub New(id As String, callback As Action, millisec As Integer)
            Me.Id = id
            Me.Callback = callback
            PeriodMillisec = millisec
            Cts = New CancellationTokenSource
        End Sub

        ''' <summary>
        ''' Starts or resumes the event timer, depending on the current pause status.
        ''' </summary>
        Public Sub StartOrResume()
            If IsPaused Then IsPaused = False

            ' Release old timer if exists, to avoid multiple instances
            Timer?.Dispose()

            ' Create new timer, combined with cancellation token for safe execution
            Timer = New Timer(
                Sub(state)
                    Dim pe = TryCast(state, PeriodicEvent)
                    If pe Is Nothing OrElse pe.IsPaused OrElse
                        pe.Cts.Token.IsCancellationRequested Then Exit Sub

                    Try
                        ' Async execution to avoid blocking Timer thread pool
                        Task.Run(Sub() pe.Callback?.Invoke(), pe.Cts.Token)
                    Catch ex As OperationCanceledException
                        ' Cancellation token operation, no need to handle
                    Catch ex As Exception
                        ' Trigger global exception event for callers to perceive
                        Instance.TriggerEventError(pe.Id, ex)
                    End Try
                End Sub, Me, 0, PeriodMillisec)
        End Sub

        ''' <summary>
        ''' Pauses the event timer and periodic execution.
        ''' </summary>
        Public Sub Pause()
            IsPaused = True
            ' Temporarily stop the timer, preserving event state
            Timer?.Change(Timeout.Infinite, 0)
        End Sub

        ''' <summary>
        ''' Stops and disposes of the event timer, releasing associated resources.
        ''' </summary>
        Public Sub StopAndDispose()
            IsPaused = True
            Cts.Cancel()
            Timer?.Change(Timeout.Infinite, 0)
            Timer?.Dispose()
            Cts.Dispose()
            Timer = Nothing
            Cts = Nothing
        End Sub
    End Class

#Region "Instance members"
    ''' <summary>
    ''' Periodic event collection, using Dictionary for fast lookup by event ID
    ''' </summary>
    Private ReadOnly _periodicEventMap As New Dictionary(Of String, PeriodicEvent)
    ''' <summary>
    ''' Thread lock (ensures safe access to shared resources)
    ''' </summary>
    Private ReadOnly _lock As New Object
    ''' <summary>
    ''' Scheduler running status (ensures single instance execution)
    ''' </summary>
    Private _isRunning As Boolean = False
#End Region

    ' Private constructor (singleton pattern)
    Private Sub New()
    End Sub

    ''' <summary>
    ''' Gets the singleton instance of the <see cref="PeriodicEventScheduler"/>.
    ''' </summary>
    Public Shared ReadOnly Property Instance As PeriodicEventScheduler
        Get
            Return _instance.Value
        End Get
    End Property

    ''' <summary>
    ''' Gets the number of currently subscribed events.
    ''' </summary>
    Public ReadOnly Property EventCount As Integer
        Get
            SyncLock _lock
                Return _periodicEventMap.Count
            End SyncLock
        End Get
    End Property

    ''' <summary>
    ''' Gets the running status of the PeriodicEventScheduler.
    ''' </summary>
    Public ReadOnly Property IsRunning As Boolean
        Get
            SyncLock _lock
                Return _isRunning
            End SyncLock
        End Get
    End Property

    ' Multi-cast delegate for EventError event (for callers to handle exceptions)
    Private _eventErrMulticast As Action(Of String, Exception)

    ''' <summary>
    ''' Event raised when an exception occurs during event execution (for callers to handle).
    ''' </summary>
    Public Custom Event EventError As Action(Of String, Exception)
        AddHandler(value As Action(Of String, Exception))
            _eventErrMulticast = CType(
                [Delegate].Combine(_eventErrMulticast, value), Action(Of String, Exception)
            )
        End AddHandler
        RemoveHandler(value As Action(Of String, Exception))
            _eventErrMulticast = CType(
                [Delegate].Remove(_eventErrMulticast, value), Action(Of String, Exception)
            )
        End RemoveHandler
        RaiseEvent(arg1 As String, arg2 As Exception)
            _eventErrMulticast?.Invoke(arg1, arg2)
        End RaiseEvent
    End Event

    ''' <summary>
    ''' Triggers the EventError event, notifying callers of an exception.
    ''' </summary>
    ''' <param name="eventId">The ID of the event that triggered the exception.</param>
    ''' <param name="ex">The exception that occurred.</param>
    Friend Sub TriggerEventError(eventId As String, ex As Exception)
        RaiseEvent EventError(eventId, ex)
    End Sub

    ''' <summary>
    ''' Subscribes to a periodic event (identified by Id) with support for cancellation via Lambda.
    ''' </summary>
    ''' <param name="eventId">Unique identifier for the event (cannot be duplicated).</param>
    ''' <param name="callback">The callback to execute at each interval.</param>
    ''' <param name="periodMs">Execution interval in milliseconds (minimum 10ms to avoid high frequency).</param>
    ''' <exception cref="ArgumentNullException">Thrown when callback is null.</exception>
    ''' <exception cref="ArgumentOutOfRangeException">Thrown when periodMs is less than 10.</exception>
    ''' <exception cref="ArgumentException">Thrown when eventId is duplicated.</exception>
    Public Sub Subscribe(eventId As String, callback As Action, Optional periodMs As Integer = 1000)
        ' Strict parameter validation
        ArgumentNullException.ThrowIfNull(eventId, NameOf(eventId))
        ArgumentNullException.ThrowIfNull(callback, NameOf(callback))
        ArgumentOutOfRangeException.ThrowIfLessThan(periodMs, 10, NameOf(periodMs))

        SyncLock _lock
            ' Avoid subscribing to the same event ID multiple times
            If _periodicEventMap.ContainsKey(eventId) Then
                Throw New ArgumentException(
                    $"Event ID '{eventId}' already exists, cannot subscribe multiple times.",
                    NameOf(eventId)
                )
            End If

            Dim pe As New PeriodicEvent(eventId, callback, periodMs)
            _periodicEventMap.Add(eventId, pe)

            ' If the scheduler is already running, start this event immediately.
            If _isRunning Then pe.StartOrResume()
        End SyncLock
    End Sub

    ''' <summary>
    ''' Unsubscribes from a periodic event (identified by Id).
    ''' </summary>
    ''' <param name="eventId">Unique identifier for the event to unsubscribe from.</param>
    ''' <returns>True if the event was successfully unsubscribed, false if the event did not exist.</returns>
    Public Function Unsubscribe(eventId As String) As Boolean
        ArgumentNullException.ThrowIfNull(eventId, NameOf(eventId))

        SyncLock _lock
            Dim pe As PeriodicEvent = Nothing
            If _periodicEventMap.TryGetValue(eventId, pe) Then
                pe.StopAndDispose()
                Return _periodicEventMap.Remove(eventId)
            End If
            Return False
        End SyncLock
    End Function

    ''' <summary>
    ''' Pauses the execution of a single periodic event (identified by Id).
    ''' </summary>
    ''' <param name="eventId">Unique identifier for the event to pause.</param>
    ''' <returns>True if the event was successfully paused, false if the event did not exist or was already paused.</returns>
    Public Function PauseEvent(eventId As String) As Boolean
        ArgumentNullException.ThrowIfNull(eventId, NameOf(eventId))

        SyncLock _lock
            Dim pe As PeriodicEvent = Nothing
            If _periodicEventMap.TryGetValue(eventId, pe) AndAlso Not pe.IsPaused Then
                pe.Pause()
                Return True
            End If
            Return False
        End SyncLock
    End Function

    ''' <summary>
    ''' Resumes the execution of a single periodic event (identified by Id).
    ''' </summary>
    ''' <param name="eventId">Unique identifier for the event to resume.</param>
    ''' <returns>True if the event was successfully resumed, false if the event did not exist or was not paused.</returns>
    Public Function ResumeEvent(eventId As String) As Boolean
        ArgumentNullException.ThrowIfNull(eventId, NameOf(eventId))

        SyncLock _lock
            Dim pe As PeriodicEvent = Nothing
            If _periodicEventMap.TryGetValue(eventId, pe) AndAlso pe.IsPaused Then
                ' Only resume if the scheduler is running
                If _isRunning Then pe.StartOrResume()
                Return True
            End If
            Return False
        End SyncLock
    End Function

    ''' <summary>
    ''' Starts the scheduler, resuming execution of all non-paused events.
    ''' </summary>
    ''' <remarks>
    ''' STICK TO this method if you want to *restart* the scheduler after it's suspended.
    ''' </remarks>
    Public Sub StartScheduler()
        SyncLock _lock
            If Not _isRunning Then
                For Each pe In _periodicEventMap.Values
                    If Not pe.IsPaused Then pe.StartOrResume()
                Next pe
                _isRunning = True
            End If
        End SyncLock
    End Sub

    ''' <summary>
    ''' Suspends the scheduler, pausing execution of all events and maintaining their states.
    ''' </summary>
    Public Sub SuspendScheduler()
        SyncLock _lock
            If _isRunning Then
                For Each pe In _periodicEventMap.Values : pe.Pause() : Next pe
                _isRunning = False
            End If
        End SyncLock
    End Sub

    ''' <summary>
    ''' Clears all events and disposes of their resources (completely resets the scheduler).
    ''' </summary>
    Public Sub ClearAllEvents()
        SyncLock _lock
            For Each pe In _periodicEventMap.Values : pe.StopAndDispose() : Next pe
            _periodicEventMap.Clear()
            _isRunning = False
        End SyncLock
    End Sub

    ''' <summary>
    ''' Gets a read-only list of all currently subscribed event IDs (for monitoring/debugging purposes).
    ''' </summary>
    ''' <returns>List of event IDs</returns>
    Public ReadOnly Property AllEventIds As List(Of String)
        Get
            SyncLock _lock
                Return New List(Of String)(_periodicEventMap.Keys)
            End SyncLock
        End Get
    End Property
End Class