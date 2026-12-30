''' <summary>
''' Thread-safe direct message system providing a one-to-one communication channel,
''' following the singleton pattern.
''' </summary>
Public NotInheritable Class DirectMessageSystem

    Private Shared ReadOnly _instance As New Lazy(Of DirectMessageSystem)(
        Function() New DirectMessageSystem,
        Threading.LazyThreadSafetyMode.ExecutionAndPublication
    )

#Region "Instance members"
    ''' <summary>
    ''' Collection of subscribers, using Dictionary for fast lookup by message type.
    ''' </summary>
    Private ReadOnly _subscribers As New Dictionary(Of String, Action(Of Object))
    ''' <summary>
    ''' Lock object for thread-safe access to the _subscribers collection.
    ''' </summary>
    Private ReadOnly _lock As New Object
#End Region

    Private Sub New()
    End Sub

    ''' <summary>
    ''' Gets the singleton instance of the <see cref="DirectMessageSystem"/>.
    ''' </summary>
    Public Shared ReadOnly Property Instance As DirectMessageSystem
        Get
            Return _instance.Value
        End Get
    End Property

    ''' <summary>
    ''' Subscribes a handler to a specific message type.
    ''' </summary>
    ''' <param name="messageType">The type of message to subscribe to.</param>
    ''' <param name="handler">The handler to invoke when a message of the specified type is sent.</param>
    ''' <returns>An action that unsubscribes this handler.</returns>
    ''' <exception cref="ArgumentNullException">Thrown when <paramref name="messageType"/> or <paramref name="handler"/> is null.</exception>
    Public Function Subscribe(messageType As String, handler As Action(Of Object)) As Action
        If String.IsNullOrEmpty(messageType) Then Throw New ArgumentNullException(NameOf(messageType))
        ArgumentNullException.ThrowIfNull(handler)

        SyncLock _lock
            _subscribers(messageType) = handler
        End SyncLock

        Return Sub() Unsubscribe(messageType, handler)
    End Function

    ''' <summary>
    ''' Sends a message of the specified type to all subscribed handlers.
    ''' </summary>
    ''' <param name="messageType">The type of message to send.</param>
    ''' <param name="content">The content of the message to pass to the handlers.</param>
    ''' <exception cref="ArgumentNullException">Thrown when <paramref name="messageType"/> is null.</exception>
    Public Sub Send(messageType As String, content As Object)
        If String.IsNullOrEmpty(messageType) Then Throw New ArgumentNullException(NameOf(messageType))

        Dim handler As Action(Of Object) = Nothing
        SyncLock _lock
            If Not _subscribers.TryGetValue(messageType, handler) Then Exit Sub
        End SyncLock

        Try
            handler.Invoke(content)
        Catch ex As Exception
            ' Log but don't crash the message pump
            Debug.WriteLine($"[{[GetType]()}] {ex.Message}")
        End Try
    End Sub

    ''' <summary>
    ''' Unsubscribes a handler from a specific message type.
    ''' </summary>
    ''' <param name="messageType">The type of message to unsubscribe from.</param>
    ''' <param name="handler">The handler to remove from the specified message type.</param>
    ''' <exception cref="ArgumentNullException">Thrown when <paramref name="messageType"/> or <paramref name="handler"/> is null.</exception>
    Public Sub Unsubscribe(messageType As String, handler As Action(Of Object))
        If String.IsNullOrEmpty(messageType) Then Throw New ArgumentNullException(NameOf(messageType))
        ArgumentNullException.ThrowIfNull(handler)

        SyncLock _lock
            Dim registered As Action(Of Object) = Nothing
            If _subscribers.TryGetValue(messageType, registered) AndAlso
                registered.Equals(handler) Then
                _subscribers.Remove(messageType)
            End If
        End SyncLock
    End Sub

    ''' <summary>
    ''' Gets the total number of subscribers across all message types.
    ''' </summary>
    Public ReadOnly Property SubscriberCount As Integer
        Get
            SyncLock _lock
                Return _subscribers.Count
            End SyncLock
        End Get
    End Property
End Class