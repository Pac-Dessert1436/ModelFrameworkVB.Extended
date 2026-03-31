Imports System.Threading

''' <summary>
''' Thread-safe singleton class for managing a priority queue of events.
''' Events are processed in order of priority, with higher priority events processed first.
''' </summary>
Public NotInheritable Class PriorityEventQueue
    Private Shared ReadOnly _instance As New Lazy(Of PriorityEventQueue)(
        Function() New PriorityEventQueue, LazyThreadSafetyMode.ExecutionAndPublication
    )

    ''' <summary>
    ''' Gets the singleton instance of the <see cref="PriorityEventQueue"/>.
    ''' </summary>
    Public Shared ReadOnly Property Instance As PriorityEventQueue
        Get
            Return _instance.Value
        End Get
    End Property

    ''' <summary>
    ''' Represents an event with a priority level.
    ''' </summary>
    Private Class PriorityEvent
        Public Property Id As String
        Public Property Priority As Integer
        Public Property Callback As Action
        Public Property CreatedTime As Date

        Public Sub New(id As String, priority As Integer, callback As Action)
            Me.Id = id
            Me.Priority = priority
            Me.Callback = callback
            CreatedTime = Date.Now
        End Sub
    End Class

    ''' <summary>
    ''' Priority queue implementation that orders items by priority (descending) and then 
    ''' by creation time (ascending).
    ''' </summary>
    Private Class ConcurrentPriorityQueue(Of T As PriorityEvent)
        Private ReadOnly _queue As New SortedSet(Of T)(
            Comparer(Of T).Create(Function(x, y)
                                      Dim priorityCompare = y.Priority.CompareTo(x.Priority)
                                      If priorityCompare <> 0 Then Return priorityCompare
                                      Return x.CreatedTime.CompareTo(y.CreatedTime)
                                  End Function)
        )
        Private ReadOnly _lock As New Object

        Public Sub Enqueue(item As T)
            SyncLock _lock
                _queue.Add(item)
            End SyncLock
        End Sub

        Public Function TryDequeue(ByRef item As T) As Boolean
            SyncLock _lock
                If _queue.Count = 0 Then
                    item = Nothing
                    Return False
                End If
                item = _queue.Min
                _queue.Remove(item)
                Return True
            End SyncLock
        End Function

        Public Function Count() As Integer
            SyncLock _lock
                Return _queue.Count
            End SyncLock
        End Function

        Public Sub Clear()
            SyncLock _lock
                _queue.Clear()
            End SyncLock
        End Sub

        Public Function Contains(id As String) As Boolean
            SyncLock _lock
                Return _queue.Any(Function(item) item.Id = id)
            End SyncLock
        End Function
    End Class

#Region "Instance members"
    ''' <summary>
    ''' Priority queue for events, ordered by priority (descending) and then by creation time (ascending).
    ''' </summary>
    Private ReadOnly _eventQueue As New ConcurrentPriorityQueue(Of PriorityEvent)
    ''' <summary>
    ''' Lock object for thread-safe operations.
    ''' </summary>
    Private ReadOnly _lock As New Object
    ''' <summary>
    ''' Flag indicating whether the queue processor is running.
    ''' </summary>
    Private _isRunning As Boolean = False
    ''' <summary>
    ''' CancellationTokenSource for stopping the queue processor.
    ''' </summary>
    Private _cts As CancellationTokenSource
    ''' <summary>
    ''' Task for processing the event queue.
    ''' </summary>
    Private _processingTask As Task
#End Region

    Private Sub New()
    End Sub

    ''' <summary>
    ''' Adds an event to the priority queue.
    ''' </summary>
    ''' <param name="eventId">Unique identifier for the event.</param>
    ''' <param name="callback">The action to be invoked when the event is processed.</param>
    ''' <param name="priority">The priority of the event (higher values = higher priority).</param>
    ''' <exception cref="ArgumentNullException">Thrown when eventId or callback is null.</exception>
    ''' <exception cref="ArgumentException">Thrown when eventId is already in the queue.</exception>
    Public Sub EnqueueEvent(eventId As String, callback As Action, Optional priority As Integer = 0)
        ArgumentNullException.ThrowIfNull(eventId, NameOf(eventId))
        ArgumentNullException.ThrowIfNull(callback, NameOf(callback))

        SyncLock _lock
            If _eventQueue.Contains(eventId) Then
                Throw New ArgumentException(
                    $"Event ID '{eventId}' already exists in the queue.",
                    NameOf(eventId)
                )
            End If

            Dim pe As New PriorityEvent(eventId, priority, callback)
            _eventQueue.Enqueue(pe)

            ' Start processing if not already running
            If Not _isRunning Then StartProcessing()
        End SyncLock
    End Sub

    ''' <summary>
    ''' Removes an event from the priority queue.
    ''' </summary>
    ''' <param name="eventId">The unique identifier of the event to remove.</param>
    ''' <returns>True if the event was successfully removed, false if the event was not found.</returns>
    ''' <exception cref="ArgumentNullException">Thrown when eventId is null.</exception>
    Public Function RemoveEvent(eventId As String) As Boolean
        ArgumentNullException.ThrowIfNull(eventId, NameOf(eventId))

        ' Note: This implementation uses a simple approach since our priority queue doesn't support efficient removal
        ' In a real-world scenario, you might want to use a more efficient data structure
        SyncLock _lock
            ' Create a new queue without the specified event
            Dim newQueue As New ConcurrentPriorityQueue(Of PriorityEvent)
            Dim removed As Boolean = False

            Dim item As PriorityEvent = Nothing
            While _eventQueue.TryDequeue(item)
                If item.Id <> eventId Then
                    newQueue.Enqueue(item)
                Else
                    removed = True
                End If
            End While

            ' Replace the old queue with the new one
            _eventQueue.Clear()
            While newQueue.TryDequeue(item)
                _eventQueue.Enqueue(item)
            End While

            Return removed
        End SyncLock
    End Function

    ''' <summary>
    ''' Starts processing the event queue.
    ''' </summary>
    Private Sub StartProcessing()
        _cts = New CancellationTokenSource
        _processingTask = Task.Run(AddressOf ProcessQueue, _cts.Token)
        _isRunning = True
    End Sub

    ''' <summary>
    ''' Processes the event queue, executing events in priority order.
    ''' </summary>
    Private Sub ProcessQueue()
        Try
            While Not _cts.Token.IsCancellationRequested
                Dim item As PriorityEvent = Nothing
                If _eventQueue.TryDequeue(item) Then
                    Try
                        item.Callback?.Invoke()
                    Catch ex As Exception
                        Debug.WriteLine($"[{[GetType]()}] Error processing event {item.Id}: {ex.Message}")
                    End Try
                Else
                    ' No events to process, sleep briefly to avoid busy-waiting
                    Thread.Sleep(10)
                End If
            End While
        Catch ex As OperationCanceledException
            ' Expected when processing is stopped
        Catch ex As Exception
            Debug.WriteLine($"[{[GetType]()}] Unexpected error: {ex.Message}")
        Finally
            _isRunning = False
        End Try
    End Sub

    ''' <summary>
    ''' Stops processing the event queue.
    ''' </summary>
    Public Sub StopProcessing()
        SyncLock _lock
            If _isRunning Then
                _cts?.Cancel()
                _processingTask?.Wait(1000) ' Wait up to 1 second for processing to stop
                _isRunning = False
            End If
        End SyncLock
    End Sub

    ''' <summary>
    ''' Gets the number of events in the queue.
    ''' </summary>
    Public ReadOnly Property QueueCount As Integer
        Get
            Return _eventQueue.Count()
        End Get
    End Property

    ''' <summary>
    ''' Gets a value indicating whether the queue processor is running.
    ''' </summary>
    Public ReadOnly Property IsRunning As Boolean
        Get
            Return _isRunning
        End Get
    End Property

    ''' <summary>
    ''' Clears all events from the queue.
    ''' </summary>
    Public Sub ClearAllEvents()
        SyncLock _lock
            _eventQueue.Clear()
        End SyncLock
    End Sub
End Class