''' <summary>
''' Utility functions for common operations.
''' </summary>
Public Module Utilities
    ''' <summary>
    ''' Creates a resolver bundle for asynchronous operations with typed results.
    ''' </summary>
    ''' <typeparam name="T">The type of the result.</typeparam>
    ''' <returns>A resolver bundle containing promise, resolve, and reject functions.</returns>
    Public Function WithResolvers(Of T)() As ResolverBundle(Of T)
        Dim tcs As New TaskCompletionSource(Of T)
        Return New ResolverBundle(Of T)(
            tcs.Task, Sub(value) tcs.SetResult(value), Sub(ex) tcs.SetException(ex))
    End Function

    ''' <summary>
    ''' Creates a resolver bundle for asynchronous operations with object results.
    ''' </summary>
    ''' <returns>A resolver bundle containing promise, resolve, and reject functions.</returns>
    Public Function WithResolvers() As ResolverBundle(Of Object)
        Dim tcs As New TaskCompletionSource(Of Object)
        Return New ResolverBundle(Of Object)(
            tcs.Task, Sub() tcs.SetResult(Nothing), Sub(ex) tcs.SetException(ex))
    End Function
End Module

''' <summary>
''' Structure containing promise, resolve, and reject functions for asynchronous operations.
''' </summary>
''' <typeparam name="T">The type of the promise result.</typeparam>
<Runtime.CompilerServices.IsReadOnly>
Public Structure ResolverBundle(Of T)
    ''' <summary>
    ''' The task representing the asynchronous operation.
    ''' </summary>
    Public ReadOnly Promise As Task(Of T)
    
    ''' <summary>
    ''' The function to resolve the promise with a value.
    ''' </summary>
    Public ReadOnly Resolve As Action(Of T)
    
    ''' <summary>
    ''' The function to reject the promise with an exception.
    ''' </summary>
    Public ReadOnly Reject As Action(Of Exception)

    ''' <summary>
    ''' Initializes a new instance of the ResolverBundle structure.
    ''' </summary>
    ''' <param name="promise">The task representing the asynchronous operation.</param>
    ''' <param name="resolve">The function to resolve the promise.</param>
    ''' <param name="reject">The function to reject the promise.</param>
    Public Sub New(promise As Task(Of T), resolve As Action(Of T), reject As Action(Of Exception))
        Me.Promise = promise : Me.Resolve = resolve : Me.Reject = reject
    End Sub
End Structure