Imports System.Collections.Concurrent
Imports System.Runtime.CompilerServices
Imports System.Threading

''' <summary>
''' Delegate for asynchronous task functions.
''' </summary>
''' <typeparam name="T">The return type of the task.</typeparam>
''' <returns>A task that returns the specified type.</returns>
Public Delegate Function TaskFunc(Of T)() As Task(Of T)

''' <summary>
''' Loader class for managing asynchronous operations with loading state tracking.
''' </summary>
Public Class Loader
    Private ReadOnly _loading As New ConcurrentDictionary(Of String, Task(Of Object))
    Private _globalLoading As Integer = 0
    Private ReadOnly _oncePool As New ConcurrentDictionary(Of String, Task(Of Object))
    Private ReadOnly _loadingTokens As New ConcurrentDictionary(Of String, String)

    ''' <summary>
    ''' Increments the global loading counter.
    ''' </summary>
    Public Sub AddGlobalLoading()
        Interlocked.Increment(_globalLoading)
    End Sub

    ''' <summary>
    ''' Decrements the global loading counter.
    ''' </summary>
    Public Sub SubGlobalLoading()
        Interlocked.Decrement(_globalLoading)
    End Sub

    ''' <summary>
    ''' Wraps an asynchronous function with loading state tracking.
    ''' </summary>
    ''' <typeparam name="TResult">The result type of the task.</typeparam>
    ''' <param name="target">The asynchronous function to wrap.</param>
    ''' <param name="methodName">The name of the method (automatically populated).</param>
    ''' <returns>A wrapped asynchronous function that tracks loading state.</returns>
    Public Function Load(Of TResult)(target As TaskFunc(Of TResult),
            <CallerMemberName> Optional methodName As String = "") As TaskFunc(Of TResult)
        Return Async Function()
                   Dim token As String = Guid.NewGuid().ToString()
                   _loadingTokens(methodName) = token

                   Dim value As Task(Of Object) = Nothing
                   If _loading.TryGetValue(token, value) Then Return CType(Await value, TResult)
                   Dim tcs As New TaskCompletionSource(Of Object)
                   _loading(token) = tcs.Task

                   AddGlobalLoading()
                   Try
                       Dim result As TResult = Await target()
                       tcs.SetResult(result)
                       Return result
                   Catch ex As Exception
                       tcs.SetException(ex)
                       Throw
                   Finally
                       _loading.TryRemove(token, Nothing)
                       SubGlobalLoading()
                       _loadingTokens.TryRemove(methodName, Nothing)
                   End Try
               End Function
    End Function

    ''' <summary>
    ''' Ensures an asynchronous function is executed only once and caches the result.
    ''' </summary>
    ''' <typeparam name="TResult">The result type of the task.</typeparam>
    ''' <param name="target">The asynchronous function to execute once.</param>
    ''' <param name="methodName">The name of the method (automatically populated).</param>
    ''' <returns>A function that executes the target only once and returns cached result.</returns>
    Public Function Once(Of TResult)(
            target As TaskFunc(Of TResult),
            <CallerMemberName> Optional methodName As String = "") As TaskFunc(Of TResult)
        Dim onceTask = Async Function()
                           Try
                               Return CObj(Await target())
                           Catch ex As Exception
                               _oncePool.TryRemove(methodName, Nothing)
                               Throw
                           End Try
                       End Function

        Return Async Function()
                   Dim value As Task(Of Object) = Nothing

                   If Not _oncePool.TryGetValue(methodName, value) Then
                       value = Task.Run(Async Function() Await onceTask())
                       _oncePool(methodName) = value
                   End If
                   Return CType(Await value, TResult)
               End Function
    End Function

    ''' <summary>
    ''' Checks if a specific method is currently loading.
    ''' </summary>
    ''' <param name="methodName">The name of the method to check (automatically populated).</param>
    ''' <returns>True if the method is loading, false otherwise.</returns>
    Public Function IsLoading(<CallerMemberName> Optional methodName As String = "") As Boolean
        Dim token As String = Nothing

        If _loadingTokens.TryGetValue(methodName, token) Then
            Return _loading.ContainsKey(token)
        End If
        Return False
    End Function

    ''' <summary>
    ''' Gets a value indicating whether any global loading operations are in progress.
    ''' </summary>
    ''' <returns>True if global loading is in progress, false otherwise.</returns>
    Public ReadOnly Property IsGlobalLoading As Boolean
        Get
            Return _globalLoading > 0
        End Get
    End Property

    ''' <summary>
    ''' Clears all loading states and cached results.
    ''' </summary>
    Public Sub Clear()
        _loading.Clear()
        _oncePool.Clear()
        _loadingTokens.Clear()
        _globalLoading = 0
    End Sub

    ''' <summary>
    ''' Gets or sets the current loader instance for global use.
    ''' </summary>
    Public Shared Property CurrentLoader As New Loader
End Class