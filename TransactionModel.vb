''' <summary>
''' Transaction interface defining execution and rollback specifications.
''' </summary>
''' <typeparam name="T">Data type for transaction state.</typeparam>
Public Interface ITransaction(Of T)
    ''' <summary>
    ''' Original state before transaction execution (used for rollback).
    ''' </summary>
    Property SavedState As T
    ''' <summary>
    ''' Commits the transaction operation.
    ''' </summary>
    Sub Commit()
    ''' <summary>
    ''' Rolls back the transaction by restoring the original state.
    ''' </summary>
    ''' <param name="ex">The exception that triggered the rollback.</param>
    Sub Rollback(ex As Exception)
End Interface

''' <summary>
''' All-purpose transaction model as a thread-safe singleton, with atomic transaction execution.
''' </summary>
''' <typeparam name="T">Data type for transaction state.</typeparam>
Public NotInheritable Class TransactionModel(Of T)
    ' Singleton instance (thread-safe)
    Private Shared ReadOnly _instance As New Lazy(Of TransactionModel(Of T))(
        Function() New TransactionModel(Of T)(),
        Threading.LazyThreadSafetyMode.ExecutionAndPublication
    )

    ''' <summary>
    ''' Global unique instance of TransactionModel(Of T).
    ''' </summary>
    Public Shared ReadOnly Property Instance As TransactionModel(Of T)
        Get
            Return _instance.Value
        End Get
    End Property

    ' Private constructor that prevents external instantiation.
    Private Sub New()
    End Sub

    ' Transaction list & thread lock
    Private ReadOnly _transactions As New List(Of ITransaction(Of T))
    Private ReadOnly _lock As New Object

    ''' <summary>
    ''' Adds a transaction to the queue of pending transactions.
    ''' </summary>
    ''' <param name="transaction">The transaction to add.</param>
    Public Sub AddTransaction(transaction As ITransaction(Of T))
        ArgumentNullException.ThrowIfNull(transaction)
        SyncLock _lock
            _transactions.Add(transaction)
        End SyncLock
    End Sub

    ''' <summary>
    ''' Atomically executes all pending transactions; either all succeed or all fail.
    ''' </summary>
    ''' <param name="rethrow">Whether to rethrow exceptions after rewinding.</param>
    ''' <param name="logAction">Optional action to log transaction status.</param>
    Public Sub ExecuteTransactions(
            Optional rethrow As Boolean = True, Optional logAction As Action(Of String) = Nothing)

        Dim transactionItems As New List(Of (trans As ITransaction(Of T), executed As Boolean))
        SyncLock _lock
            If _transactions.Count = 0 Then Exit Sub
            _transactions.ForEach(Sub(trans) transactionItems.Add((trans, False)))
            _transactions.Clear()
        End SyncLock
        Try
            For Each itm In transactionItems
                itm.trans.Commit()
                logAction?.Invoke($"Transaction committed: {itm.trans.GetType()}")
                itm.executed = True
            Next itm
        Catch ex As Exception
            logAction?.Invoke($"Transaction failed with '{ex.GetType()}': {ex.Message}")
            For Each itm In transactionItems
                If Not itm.executed Then Exit For
                Try
                    itm.trans.Rollback(ex)
                Catch rollbackEx As Exception
                    logAction?.Invoke($"Rollback failed for {itm.trans.GetType()}: {rollbackEx.Message}")
                End Try
            Next itm
            If rethrow Then Throw New InvalidOperationException(
                "Transaction execution failed - all operations rolled back.", ex)
        End Try
    End Sub

    ''' <summary>
    ''' Gets the number of pending transactions in the queue.
    ''' </summary>
    Public ReadOnly Property PendingTransactionCount As Integer
        Get
            SyncLock _lock
                Return _transactions.Count
            End SyncLock
        End Get
    End Property

    ''' <summary>
    ''' Resets/clears all pending transactions.
    ''' </summary>
    Public Sub ResetTransactions()
        SyncLock _lock
            _transactions.Clear()
        End SyncLock
    End Sub
End Class