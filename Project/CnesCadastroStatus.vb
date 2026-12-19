Imports MySql.Data.MySqlClient

Friend NotInheritable Class CnesCadastroStatusRepository
    Private ReadOnly connectionString As String

    Public Sub New()
        connectionString = String.Format(
            "Server={0};User ID={1};Password={2};Database=cnes;Charset=utf8mb4;SslMode=Disabled;AllowPublicKeyRetrieval=True;",
            My.Settings.server,
            My.Settings.user,
            My.Settings.password)
    End Sub

    Public Function Sincronizar(solicitacoes As IEnumerable(Of CnesSolicitacao)) As Dictionary(Of String, String)
        Dim itens = solicitacoes.
            Where(Function(item) item IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(item.Protocolo)).
            ToList()
        Dim status As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        If itens.Count = 0 Then Return status

        Using conexao As New MySqlConnection(connectionString)
            conexao.Open()
            Using transacao = conexao.BeginTransaction()
                For Each item In itens
                    Using comando As New MySqlCommand(
                        "INSERT INTO cadastro_cnes (id_solicitacao, protocolo, nome_unidade, status, data_recebimento) " &
                        "VALUES (@id, @protocolo, @unidade, 'PENDENTE', @recebido) " &
                        "ON DUPLICATE KEY UPDATE " &
                        "protocolo = VALUES(protocolo), " &
                        "nome_unidade = VALUES(nome_unidade), " &
                        "data_recebimento = VALUES(data_recebimento);", conexao, transacao)
                        comando.Parameters.AddWithValue("@id", If(item.Id, String.Empty))
                        comando.Parameters.AddWithValue("@protocolo", item.Protocolo)
                        comando.Parameters.AddWithValue("@unidade", If(item.Unidade, String.Empty))
                        comando.Parameters.AddWithValue("@recebido", DataOuNulo(item.Recebido))
                        comando.ExecuteNonQuery()
                    End Using
                Next
                transacao.Commit()
            End Using

            Using comando As New MySqlCommand("SELECT protocolo, status FROM cadastro_cnes;", conexao)
                Using leitor = comando.ExecuteReader()
                    While leitor.Read()
                        Dim protocolo = If(leitor.IsDBNull(0), String.Empty, leitor.GetString(0))
                        Dim valor = If(leitor.IsDBNull(1), "PENDENTE", leitor.GetString(1))
                        If Not String.IsNullOrWhiteSpace(protocolo) Then status(protocolo) = valor
                    End While
                End Using
            End Using
        End Using

        Return status
    End Function

    Public Sub MarcarConcluido(protocolo As String,
                               cnes As String,
                               usuario As String,
                               observacao As String)
        AtualizarStatus(protocolo, "CONCLUIDO", cnes, usuario, observacao, Nothing)
    End Sub

    Public Sub MarcarErro(protocolo As String,
                          usuario As String,
                          erro As String)
        AtualizarStatus(protocolo, "ERRO", Nothing, usuario, Nothing, erro)
    End Sub

    Public Sub AtualizarStatusManual(protocolo As String,
                                      status As String,
                                      usuario As String)
        Dim statusPermitidos = New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
            "PENDENTE", "CONCLUIDO", "ERRO", "CANCELADO", "EXCLUIDO"
        }
        If Not statusPermitidos.Contains(status) Then
            Throw New ArgumentException("Status inválido.", NameOf(status))
        End If

        AtualizarStatus(protocolo, status.ToUpperInvariant(), Nothing, usuario,
                        "Status alterado manualmente pela consulta de solicitações.", Nothing)
    End Sub

    Public Sub Excluir(protocolo As String)
        AtualizarStatus(protocolo, "EXCLUIDO", Nothing, Environment.UserName,
                        "Solicitação excluída manualmente da fila de pendências.", Nothing)
    End Sub

    Private Sub AtualizarStatus(protocolo As String,
                                novoStatus As String,
                                cnes As String,
                                usuario As String,
                                observacao As String,
                                erro As String)
        If String.IsNullOrWhiteSpace(protocolo) Then Throw New ArgumentException("O protocolo é obrigatório.", NameOf(protocolo))

        Using conexao As New MySqlConnection(connectionString)
            conexao.Open()
            Using transacao = conexao.BeginTransaction()
                Dim statusAnterior As String = Nothing
                Using consulta As New MySqlCommand("SELECT status FROM cadastro_cnes WHERE protocolo = @protocolo FOR UPDATE;", conexao, transacao)
                    consulta.Parameters.AddWithValue("@protocolo", protocolo)
                    Dim valor = consulta.ExecuteScalar()
                    If valor IsNot Nothing AndAlso valor IsNot DBNull.Value Then statusAnterior = Convert.ToString(valor)
                End Using

                Using comando As New MySqlCommand(
                    "UPDATE cadastro_cnes SET status = @status, cnes = COALESCE(@cnes, cnes), " &
                    "usuario_conclusao = @usuario, data_conclusao = CASE WHEN @status = 'CONCLUIDO' THEN NOW() ELSE data_conclusao END, " &
                    "ultima_atualizacao = CURRENT_TIMESTAMP, observacao = COALESCE(@observacao, observacao), " &
                    "ultimo_erro = @erro WHERE protocolo = @protocolo;", conexao, transacao)
                    comando.Parameters.AddWithValue("@status", novoStatus)
                    comando.Parameters.AddWithValue("@cnes", If(String.IsNullOrWhiteSpace(cnes), CType(DBNull.Value, Object), cnes))
                    comando.Parameters.AddWithValue("@usuario", If(String.IsNullOrWhiteSpace(usuario), CType(DBNull.Value, Object), usuario))
                    comando.Parameters.AddWithValue("@observacao", If(String.IsNullOrWhiteSpace(observacao), CType(DBNull.Value, Object), observacao))
                    comando.Parameters.AddWithValue("@erro", If(String.IsNullOrWhiteSpace(erro), CType(DBNull.Value, Object), erro))
                    comando.Parameters.AddWithValue("@protocolo", protocolo)
                    comando.ExecuteNonQuery()
                End Using

                Using historico As New MySqlCommand(
                    "INSERT INTO cadastro_cnes_historico (cadastro_id, status_anterior, status_novo, usuario, observacao) " &
                    "SELECT id, @anterior, @novo, @usuario, COALESCE(@observacao, @erro) FROM cadastro_cnes WHERE protocolo = @protocolo;", conexao, transacao)
                    historico.Parameters.AddWithValue("@anterior", If(String.IsNullOrWhiteSpace(statusAnterior), CType(DBNull.Value, Object), statusAnterior))
                    historico.Parameters.AddWithValue("@novo", novoStatus)
                    historico.Parameters.AddWithValue("@usuario", If(String.IsNullOrWhiteSpace(usuario), CType(DBNull.Value, Object), usuario))
                    historico.Parameters.AddWithValue("@observacao", If(String.IsNullOrWhiteSpace(observacao), CType(DBNull.Value, Object), observacao))
                    historico.Parameters.AddWithValue("@erro", If(String.IsNullOrWhiteSpace(erro), CType(DBNull.Value, Object), erro))
                    historico.Parameters.AddWithValue("@protocolo", protocolo)
                    historico.ExecuteNonQuery()
                End Using
                transacao.Commit()
            End Using
        End Using
    End Sub

    Private Shared Function DataOuNulo(valor As String) As Object
        Dim data As DateTime
        If DateTime.TryParse(valor, data) Then Return data
        Return DBNull.Value
    End Function
End Class
