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
                GarantirEstruturaExclusoesSolicitacoes(conexao, transacao)
                For Each item In itens
                    If SolicitacaoFoiExcluida(conexao, transacao, item.Protocolo) Then Continue For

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

            Using comando As New MySqlCommand("SELECT protocolo FROM cadastro_cnes_excluidas;", conexao)
                Using leitor = comando.ExecuteReader()
                    While leitor.Read()
                        Dim protocolo = If(leitor.IsDBNull(0), String.Empty, leitor.GetString(0))
                        If Not String.IsNullOrWhiteSpace(protocolo) Then status(protocolo) = "__EXCLUIDO_DEFINITIVO__"
                    End While
                End Using
            End Using
        End Using

        Return status
    End Function

    Public Function SincronizarMovimentacoes(movimentacoes As IEnumerable(Of CnesMovimentacao)) As Dictionary(Of String, String)
        Dim itens = movimentacoes.
            Where(Function(item) item IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(item.Protocolo) AndAlso
                                Not String.IsNullOrWhiteSpace(item.Cpf)).
            ToList()
        Dim status As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        If itens.Count = 0 Then Return status

        Using conexao As New MySqlConnection(connectionString)
            conexao.Open()
            Using transacao = conexao.BeginTransaction()
                GarantirEstruturaMovimentacoes(conexao, transacao)
                GarantirEstruturaExclusoesMovimentacoes(conexao, transacao)

                For Each item In itens
                    If MovimentacaoFoiExcluida(conexao, transacao, item.Chave) Then Continue For

                    Using comando As New MySqlCommand(
                        "INSERT INTO movimentacoes_cnes (chave_movimentacao, protocolo, cpf, nome_profissional, " &
                        "data_registro, data_inicio, equipe_atual, ine_atual, cnes_atual, nova_equipe, novo_ine, " &
                        "novo_cnes, cbo, descricao_cbo, numero_conselho, carga_horaria, forma_contrato_estabelecimento, " &
                        "forma_contrato_empregador, detalhamento, json_original, status) " &
                        "VALUES (@chave, @protocolo, @cpf, @nome, @data_registro, @data_inicio, @equipe_atual, " &
                        "@ine_atual, @cnes_atual, @nova_equipe, @novo_ine, @novo_cnes, @cbo, @descricao_cbo, @numero_conselho, " &
                        "@carga_horaria, @forma_estabelecimento, @forma_empregador, @detalhamento, @json, 'PENDENTE') " &
                        "ON DUPLICATE KEY UPDATE " &
                        "protocolo = VALUES(protocolo), cpf = VALUES(cpf), nome_profissional = VALUES(nome_profissional), " &
                        "data_registro = VALUES(data_registro), data_inicio = VALUES(data_inicio), " &
                        "equipe_atual = VALUES(equipe_atual), ine_atual = VALUES(ine_atual), cnes_atual = VALUES(cnes_atual), " &
                        "nova_equipe = VALUES(nova_equipe), novo_ine = VALUES(novo_ine), novo_cnes = VALUES(novo_cnes), " &
                        "cbo = VALUES(cbo), descricao_cbo = VALUES(descricao_cbo), numero_conselho = VALUES(numero_conselho), " &
                        "carga_horaria = VALUES(carga_horaria), " &
                        "forma_contrato_estabelecimento = VALUES(forma_contrato_estabelecimento), " &
                        "forma_contrato_empregador = VALUES(forma_contrato_empregador), detalhamento = VALUES(detalhamento), " &
                        "json_original = VALUES(json_original), ultima_atualizacao = CURRENT_TIMESTAMP;", conexao, transacao)
                        comando.Parameters.AddWithValue("@chave", item.Chave)
                        comando.Parameters.AddWithValue("@protocolo", item.Protocolo)
                        comando.Parameters.AddWithValue("@cpf", item.Cpf)
                        comando.Parameters.AddWithValue("@nome", If(item.Nome, String.Empty))
                        comando.Parameters.AddWithValue("@data_registro", DataOuNulo(item.RegistradoEm))
                        comando.Parameters.AddWithValue("@data_inicio", DataOuNulo(item.DataInicio))
                        comando.Parameters.AddWithValue("@equipe_atual", item.EquipeAtualNome)
                        comando.Parameters.AddWithValue("@ine_atual", item.EquipeAtualIne)
                        comando.Parameters.AddWithValue("@cnes_atual", item.EquipeAtualCnes)
                        comando.Parameters.AddWithValue("@nova_equipe", item.NovaEquipeNome)
                        comando.Parameters.AddWithValue("@novo_ine", item.NovaEquipeIne)
                        comando.Parameters.AddWithValue("@novo_cnes", item.NovaEquipeCnes)
                        comando.Parameters.AddWithValue("@cbo", item.CboCodigo)
                        comando.Parameters.AddWithValue("@descricao_cbo", item.CboDescricao)
                        comando.Parameters.AddWithValue("@numero_conselho", item.NumeroConselho)
                        comando.Parameters.AddWithValue("@carga_horaria", item.CargaHorariaSemanal)
                        comando.Parameters.AddWithValue("@forma_estabelecimento",
                                                        MontarCodigoDescricao(item.FormaContratoEstabelecimentoCodigo,
                                                                              item.FormaContratoEstabelecimentoDescricao))
                        comando.Parameters.AddWithValue("@forma_empregador",
                                                        MontarCodigoDescricao(item.FormaContratoEmpregadorCodigo,
                                                                              item.FormaContratoEmpregadorDescricao))
                        comando.Parameters.AddWithValue("@detalhamento",
                                                        MontarCodigoDescricao(item.DetalhamentoCodigo,
                                                                              item.DetalhamentoDescricao))
                        comando.Parameters.AddWithValue("@json", item.JsonOriginal)
                        comando.ExecuteNonQuery()
                    End Using
                Next
                transacao.Commit()
            End Using

            Using comando As New MySqlCommand("SELECT chave_movimentacao, status FROM movimentacoes_cnes;", conexao)
                Using leitor = comando.ExecuteReader()
                    While leitor.Read()
                        Dim chave = If(leitor.IsDBNull(0), String.Empty, leitor.GetString(0))
                        Dim valor = If(leitor.IsDBNull(1), "PENDENTE", leitor.GetString(1))
                        If Not String.IsNullOrWhiteSpace(chave) Then status(chave) = valor
                    End While
                End Using
            End Using

            Using comando As New MySqlCommand("SELECT chave_movimentacao FROM movimentacoes_cnes_excluidas;", conexao)
                Using leitor = comando.ExecuteReader()
                    While leitor.Read()
                        Dim chave = If(leitor.IsDBNull(0), String.Empty, leitor.GetString(0))
                        If Not String.IsNullOrWhiteSpace(chave) Then status(chave) = "__EXCLUIDO_DEFINITIVO__"
                    End While
                End Using
            End Using

        End Using

        Return status
    End Function

    Public Sub AtualizarStatusMovimentacao(chave As String,
                                           status As String,
                                           usuario As String)
        Dim statusPermitidos = New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
            "PENDENTE", "CONCLUIDO", "ERRO", "CANCELADO", "EXCLUIDO"
        }
        If String.IsNullOrWhiteSpace(chave) Then Throw New ArgumentException("A chave da movimentação é obrigatória.", NameOf(chave))
        If Not statusPermitidos.Contains(status) Then Throw New ArgumentException("Status inválido.", NameOf(status))

        Using conexao As New MySqlConnection(connectionString)
            conexao.Open()
            Using transacao = conexao.BeginTransaction()
                GarantirEstruturaMovimentacoes(conexao, transacao)
                Dim statusAnterior As String = Nothing
                Dim id As Long = 0
                Using consulta As New MySqlCommand(
                    "SELECT id, status FROM movimentacoes_cnes WHERE chave_movimentacao = @chave FOR UPDATE;",
                    conexao, transacao)
                    consulta.Parameters.AddWithValue("@chave", chave)
                    Using leitor = consulta.ExecuteReader()
                        If leitor.Read() Then
                            id = Convert.ToInt64(leitor("id"))
                            If Not leitor.IsDBNull(1) Then statusAnterior = Convert.ToString(leitor("status"))
                        End If
                    End Using
                End Using

                If id = 0 Then Throw New InvalidOperationException("A movimentação não foi encontrada no banco cnes.")

                Using comando As New MySqlCommand(
                    "UPDATE movimentacoes_cnes SET status = @status, usuario_atualizacao = @usuario, " &
                    "data_conclusao = CASE WHEN @status = 'CONCLUIDO' THEN NOW() ELSE data_conclusao END, " &
                    "ultima_atualizacao = CURRENT_TIMESTAMP WHERE id = @id;", conexao, transacao)
                    comando.Parameters.AddWithValue("@status", status.ToUpperInvariant())
                    comando.Parameters.AddWithValue("@usuario", If(String.IsNullOrWhiteSpace(usuario), CType(DBNull.Value, Object), usuario))
                    comando.Parameters.AddWithValue("@id", id)
                    comando.ExecuteNonQuery()
                End Using

                Using historico As New MySqlCommand(
                    "INSERT INTO movimentacoes_cnes_historico (movimentacao_id, status_anterior, status_novo, usuario, observacao) " &
                    "VALUES (@id, @anterior, @novo, @usuario, @observacao);", conexao, transacao)
                    historico.Parameters.AddWithValue("@id", id)
                    historico.Parameters.AddWithValue("@anterior", If(String.IsNullOrWhiteSpace(statusAnterior), CType(DBNull.Value, Object), statusAnterior))
                    historico.Parameters.AddWithValue("@novo", status.ToUpperInvariant())
                    historico.Parameters.AddWithValue("@usuario", If(String.IsNullOrWhiteSpace(usuario), CType(DBNull.Value, Object), usuario))
                    historico.Parameters.AddWithValue("@observacao", "Status alterado manualmente pela movimentação de equipes.")
                    historico.ExecuteNonQuery()
                End Using
                transacao.Commit()
            End Using
        End Using
    End Sub

    Public Sub ExcluirMovimentacaoDefinitivamente(chave As String,
                                                  usuario As String)
        If String.IsNullOrWhiteSpace(chave) Then Throw New ArgumentException("A chave da movimentação é obrigatória.", NameOf(chave))

        Using conexao As New MySqlConnection(connectionString)
            conexao.Open()
            Using transacao = conexao.BeginTransaction()
                GarantirEstruturaMovimentacoes(conexao, transacao)
                GarantirEstruturaExclusoesMovimentacoes(conexao, transacao)

                Dim id As Long = 0
                Using consulta As New MySqlCommand(
                    "SELECT id FROM movimentacoes_cnes WHERE chave_movimentacao = @chave FOR UPDATE;",
                    conexao, transacao)
                    consulta.Parameters.AddWithValue("@chave", chave)
                    Using leitor = consulta.ExecuteReader()
                        If leitor.Read() Then
                            id = Convert.ToInt64(leitor("id"))
                        End If
                    End Using
                End Using

                Using exclusao As New MySqlCommand(
                    "INSERT INTO movimentacoes_cnes_excluidas (chave_movimentacao, usuario) VALUES (@chave, @usuario) " &
                    "ON DUPLICATE KEY UPDATE usuario = VALUES(usuario), excluido_em = CURRENT_TIMESTAMP;",
                    conexao, transacao)
                    exclusao.Parameters.AddWithValue("@chave", chave)
                    exclusao.Parameters.AddWithValue("@usuario", If(String.IsNullOrWhiteSpace(usuario), CType(DBNull.Value, Object), usuario))
                    exclusao.ExecuteNonQuery()
                End Using

                If id = 0 Then
                    ' A exclusão é idempotente: se o registro já foi removido,
                    ' não há nada mais para apagar.
                    transacao.Commit()
                    Return
                End If

                Using historico As New MySqlCommand(
                    "DELETE FROM movimentacoes_cnes_historico WHERE movimentacao_id = @id;",
                    conexao, transacao)
                    historico.Parameters.AddWithValue("@id", id)
                    historico.ExecuteNonQuery()
                End Using

                Using comando As New MySqlCommand(
                    "DELETE FROM movimentacoes_cnes WHERE id = @id;",
                    conexao, transacao)
                    comando.Parameters.AddWithValue("@id", id)
                    comando.ExecuteNonQuery()
                End Using

                transacao.Commit()
            End Using
        End Using
    End Sub

    Public Sub SalvarMovimentacao(movimento As CnesMovimentacao,
                                  usuario As String)
        If movimento Is Nothing OrElse String.IsNullOrWhiteSpace(movimento.Chave) Then
            Throw New ArgumentException("A movimentação selecionada é obrigatória.", NameOf(movimento))
        End If

        Using conexao As New MySqlConnection(connectionString)
            conexao.Open()
            Using transacao = conexao.BeginTransaction()
                GarantirEstruturaMovimentacoes(conexao, transacao)

                Dim id As Long = 0
                Dim statusAnterior As String = Nothing
                Using consulta As New MySqlCommand(
                    "SELECT id, status FROM movimentacoes_cnes WHERE chave_movimentacao = @chave FOR UPDATE;",
                    conexao, transacao)
                    consulta.Parameters.AddWithValue("@chave", movimento.Chave)
                    Using leitor = consulta.ExecuteReader()
                        If leitor.Read() Then
                            id = Convert.ToInt64(leitor("id"))
                            If Not leitor.IsDBNull(1) Then statusAnterior = Convert.ToString(leitor("status"))
                        End If
                    End Using
                End Using

                If id = 0 Then Throw New InvalidOperationException("A movimentação não foi encontrada no banco cnes.")

                Using comando As New MySqlCommand(
                    "UPDATE movimentacoes_cnes SET cpf = @cpf, nome_profissional = @nome, data_inicio = @data_inicio, " &
                    "equipe_atual = @equipe_atual, ine_atual = @ine_atual, cnes_atual = @cnes_atual, " &
                    "nova_equipe = @nova_equipe, novo_ine = @novo_ine, novo_cnes = @novo_cnes, " &
                    "cbo = @cbo, descricao_cbo = @descricao_cbo, numero_conselho = @numero_conselho, carga_horaria = @carga_horaria, " &
                    "forma_contrato_estabelecimento = @forma_estabelecimento, " &
                    "forma_contrato_empregador = @forma_empregador, detalhamento = @detalhamento, " &
                    "status = 'CONCLUIDO', usuario_atualizacao = @usuario, data_conclusao = CURRENT_TIMESTAMP, " &
                    "ultima_atualizacao = CURRENT_TIMESTAMP WHERE id = @id;", conexao, transacao)
                    AdicionarParametrosDadosMovimentacao(comando, movimento)
                    comando.Parameters.AddWithValue("@usuario", If(String.IsNullOrWhiteSpace(usuario), CType(DBNull.Value, Object), usuario))
                    comando.Parameters.AddWithValue("@id", id)
                    comando.ExecuteNonQuery()
                End Using

                Using historico As New MySqlCommand(
                    "INSERT INTO movimentacoes_cnes_historico (movimentacao_id, status_anterior, status_novo, usuario, observacao) " &
                    "VALUES (@id, @anterior, 'CONCLUIDO', @usuario, @observacao);", conexao, transacao)
                    historico.Parameters.AddWithValue("@id", id)
                    historico.Parameters.AddWithValue("@anterior", If(String.IsNullOrWhiteSpace(statusAnterior), CType(DBNull.Value, Object), statusAnterior))
                    historico.Parameters.AddWithValue("@usuario", If(String.IsNullOrWhiteSpace(usuario), CType(DBNull.Value, Object), usuario))
                    historico.Parameters.AddWithValue("@observacao", "Movimentação gravada no banco cnes.")
                    historico.ExecuteNonQuery()
                End Using
                transacao.Commit()
            End Using
        End Using
    End Sub

    Private Shared Sub GarantirEstruturaMovimentacoes(conexao As MySqlConnection,
                                                       transacao As MySqlTransaction)
        Const sql As String =
            "CREATE TABLE IF NOT EXISTS movimentacoes_cnes (" &
            "id BIGINT NOT NULL AUTO_INCREMENT, " &
            "chave_movimentacao VARCHAR(300) NOT NULL, " &
            "protocolo VARCHAR(150) NOT NULL, " &
            "cpf VARCHAR(11) NOT NULL, " &
            "nome_profissional VARCHAR(180) NULL, " &
            "data_registro DATETIME NULL, data_inicio DATE NULL, " &
            "equipe_atual VARCHAR(180) NULL, ine_atual VARCHAR(20) NULL, cnes_atual VARCHAR(20) NULL, " &
            "nova_equipe VARCHAR(180) NULL, novo_ine VARCHAR(20) NULL, novo_cnes VARCHAR(20) NULL, " &
            "cbo VARCHAR(10) NULL, descricao_cbo VARCHAR(180) NULL, numero_conselho VARCHAR(180) NULL, " &
            "carga_horaria DECIMAL(6,2) NULL, " &
            "forma_contrato_estabelecimento VARCHAR(180) NULL, forma_contrato_empregador VARCHAR(180) NULL, " &
            "detalhamento VARCHAR(180) NULL, json_original LONGTEXT NULL, " &
            "status VARCHAR(20) NOT NULL DEFAULT 'PENDENTE', " &
            "usuario_atualizacao VARCHAR(120) NULL, data_conclusao DATETIME NULL, " &
            "ultima_atualizacao TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP, " &
            "PRIMARY KEY (id), UNIQUE KEY uq_movimentacao_chave (chave_movimentacao), " &
            "KEY ix_movimentacao_status (status), KEY ix_movimentacao_protocolo (protocolo)" &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4; " &
            "CREATE TABLE IF NOT EXISTS movimentacoes_cnes_historico (" &
            "id BIGINT NOT NULL AUTO_INCREMENT, movimentacao_id BIGINT NOT NULL, " &
            "status_anterior VARCHAR(20) NULL, status_novo VARCHAR(20) NOT NULL, " &
            "usuario VARCHAR(120) NULL, observacao TEXT NULL, criado_em TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP, " &
            "PRIMARY KEY (id), KEY ix_movimentacao_historico (movimentacao_id), " &
            "CONSTRAINT fk_movimentacao_historico FOREIGN KEY (movimentacao_id) REFERENCES movimentacoes_cnes(id)" &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;"

        For Each comandoSql In sql.Split(";"c)
            If String.IsNullOrWhiteSpace(comandoSql) Then Continue For
            Using comando As New MySqlCommand(comandoSql, conexao, transacao)
                comando.ExecuteNonQuery()
            End Using
        Next

        Using verifica As New MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = DATABASE() " &
            "AND table_name = 'movimentacoes_cnes' AND column_name = 'numero_conselho';",
            conexao, transacao)
            If Convert.ToInt64(verifica.ExecuteScalar()) = 0 Then
                Using altera As New MySqlCommand(
                    "ALTER TABLE movimentacoes_cnes ADD COLUMN numero_conselho VARCHAR(180) NULL AFTER descricao_cbo;",
                    conexao, transacao)
                    altera.ExecuteNonQuery()
                End Using
            End If
        End Using
    End Sub

    Private Shared Sub GarantirEstruturaExclusoesMovimentacoes(conexao As MySqlConnection,
                                                               transacao As MySqlTransaction)
        Const sql As String =
            "CREATE TABLE IF NOT EXISTS movimentacoes_cnes_excluidas (" &
            "chave_movimentacao VARCHAR(300) NOT NULL, usuario VARCHAR(120) NULL, " &
            "excluido_em TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP, " &
            "PRIMARY KEY (chave_movimentacao)" &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;"

        Using comando As New MySqlCommand(sql, conexao, transacao)
            comando.ExecuteNonQuery()
        End Using
    End Sub

    Private Shared Function MovimentacaoFoiExcluida(conexao As MySqlConnection,
                                                    transacao As MySqlTransaction,
                                                    chave As String) As Boolean
        Using comando As New MySqlCommand(
            "SELECT COUNT(*) FROM movimentacoes_cnes_excluidas WHERE chave_movimentacao = @chave;",
            conexao, transacao)
            comando.Parameters.AddWithValue("@chave", chave)
            Return Convert.ToInt64(comando.ExecuteScalar()) > 0
        End Using
    End Function

    Private Shared Function MontarCodigoDescricao(codigo As String, descricao As String) As String
        If String.IsNullOrWhiteSpace(codigo) Then Return If(descricao, String.Empty).Trim()
        If String.IsNullOrWhiteSpace(descricao) Then Return codigo.Trim()
        Return codigo.Trim() & " - " & descricao.Trim()
    End Function

    Private Shared Sub AdicionarParametrosDadosMovimentacao(comando As MySqlCommand,
                                                             movimento As CnesMovimentacao)
        comando.Parameters.AddWithValue("@cpf", movimento.Cpf)
        comando.Parameters.AddWithValue("@nome", If(movimento.Nome, String.Empty))
        comando.Parameters.AddWithValue("@data_inicio", DataOuNulo(movimento.DataInicio))
        comando.Parameters.AddWithValue("@equipe_atual", movimento.EquipeAtualNome)
        comando.Parameters.AddWithValue("@ine_atual", movimento.EquipeAtualIne)
        comando.Parameters.AddWithValue("@cnes_atual", movimento.EquipeAtualCnes)
        comando.Parameters.AddWithValue("@nova_equipe", movimento.NovaEquipeNome)
        comando.Parameters.AddWithValue("@novo_ine", movimento.NovaEquipeIne)
        comando.Parameters.AddWithValue("@novo_cnes", movimento.NovaEquipeCnes)
        comando.Parameters.AddWithValue("@cbo", movimento.CboCodigo)
        comando.Parameters.AddWithValue("@descricao_cbo", movimento.CboDescricao)
        comando.Parameters.AddWithValue("@numero_conselho", movimento.NumeroConselho)
        comando.Parameters.AddWithValue("@carga_horaria", movimento.CargaHorariaSemanal)
        comando.Parameters.AddWithValue("@forma_estabelecimento",
                                        MontarCodigoDescricao(movimento.FormaContratoEstabelecimentoCodigo,
                                                              movimento.FormaContratoEstabelecimentoDescricao))
        comando.Parameters.AddWithValue("@forma_empregador",
                                        MontarCodigoDescricao(movimento.FormaContratoEmpregadorCodigo,
                                                              movimento.FormaContratoEmpregadorDescricao))
        comando.Parameters.AddWithValue("@detalhamento",
                                        MontarCodigoDescricao(movimento.DetalhamentoCodigo,
                                                              movimento.DetalhamentoDescricao))
    End Sub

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

    Public Sub ExcluirSolicitacaoDefinitivamente(protocolo As String)
        If String.IsNullOrWhiteSpace(protocolo) Then Throw New ArgumentException("O protocolo é obrigatório.", NameOf(protocolo))

        Using conexao As New MySqlConnection(connectionString)
            conexao.Open()
            Using transacao = conexao.BeginTransaction()
                GarantirEstruturaExclusoesSolicitacoes(conexao, transacao)
                Dim id As Long = 0
                Using consulta As New MySqlCommand(
                    "SELECT id FROM cadastro_cnes WHERE protocolo = @protocolo FOR UPDATE;",
                    conexao, transacao)
                    consulta.Parameters.AddWithValue("@protocolo", protocolo)
                    Using leitor = consulta.ExecuteReader()
                        If leitor.Read() Then id = Convert.ToInt64(leitor("id"))
                    End Using
                End Using

                Using exclusao As New MySqlCommand(
                    "INSERT INTO cadastro_cnes_excluidas (protocolo, usuario) VALUES (@protocolo, @usuario) " &
                    "ON DUPLICATE KEY UPDATE usuario = VALUES(usuario), excluido_em = CURRENT_TIMESTAMP;",
                    conexao, transacao)
                    exclusao.Parameters.AddWithValue("@protocolo", protocolo)
                    exclusao.Parameters.AddWithValue("@usuario", Environment.UserName)
                    exclusao.ExecuteNonQuery()
                End Using

                If id = 0 Then
                    transacao.Commit()
                    Return
                End If

                Using historico As New MySqlCommand(
                    "DELETE FROM cadastro_cnes_historico WHERE cadastro_id = @id;",
                    conexao, transacao)
                    historico.Parameters.AddWithValue("@id", id)
                    historico.ExecuteNonQuery()
                End Using

                Using comando As New MySqlCommand(
                    "DELETE FROM cadastro_cnes WHERE id = @id;",
                    conexao, transacao)
                    comando.Parameters.AddWithValue("@id", id)
                    comando.ExecuteNonQuery()
                End Using

                transacao.Commit()
            End Using
        End Using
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

    Private Shared Sub GarantirEstruturaExclusoesSolicitacoes(conexao As MySqlConnection,
                                                               transacao As MySqlTransaction)
        Const sql As String =
            "CREATE TABLE IF NOT EXISTS cadastro_cnes_excluidas (" &
            "protocolo VARCHAR(150) NOT NULL, usuario VARCHAR(120) NULL, " &
            "excluido_em TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP, " &
            "PRIMARY KEY (protocolo)" &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;"

        Using comando As New MySqlCommand(sql, conexao, transacao)
            comando.ExecuteNonQuery()
        End Using
    End Sub

    Private Shared Function SolicitacaoFoiExcluida(conexao As MySqlConnection,
                                                   transacao As MySqlTransaction,
                                                   protocolo As String) As Boolean
        Using comando As New MySqlCommand(
            "SELECT COUNT(*) FROM cadastro_cnes_excluidas WHERE protocolo = @protocolo;",
            conexao, transacao)
            comando.Parameters.AddWithValue("@protocolo", protocolo)
            Return Convert.ToInt64(comando.ExecuteScalar()) > 0
        End Using
    End Function

    Private Shared Function DataOuNulo(valor As String) As Object
        Dim data As DateTime
        If DateTime.TryParse(valor, data) Then Return data
        Return DBNull.Value
    End Function
End Class
