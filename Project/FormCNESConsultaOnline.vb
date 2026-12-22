Option Strict On
Imports System.Globalization
Imports System.Net.Http
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Text
Imports System.Text.RegularExpressions
Imports Google.Apis.Auth.OAuth2.Responses
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Friend NotInheritable Class FormCNESConsultaOnline
    Inherits Form

    Private ReadOnly consulta As New CnesConsultaGoogle()
    Private ReadOnly cadastroStatus As New CnesCadastroStatusRepository()
    Private ReadOnly tempoVida As New CancellationTokenSource()
    Private itens As New List(Of CnesSolicitacao)
    Private movimentacoes As New List(Of CnesMovimentacao)
    Private statusPorProtocolo As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
    Private statusPorMovimentacao As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
    Private ReadOnly descricoesEstabelecimento As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
    Private ReadOnly descricoesEmpregador As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
    Private ReadOnly descricoesDetalhamento As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
    Private ReadOnly descricoesCboProfissionais As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
    Private atualizandoStatus As Boolean
    Private Shared ReadOnly StatusDisponiveis() As String = {
        "PENDENTE", "CONCLUIDO", "CANCELADO", "EXCLUIDO"
    }
    Private Shared ReadOnly StatusConhecidos() As String = {
        "PENDENTE", "CONCLUIDO", "ERRO", "CANCELADO", "EXCLUIDO"
    }
    Private Const StatusExcluidoDefinitivamente As String = "__EXCLUIDO_DEFINITIVO__"
    Friend WithEvents atualizar As Button
    Friend WithEvents filtros As TextBox
    Friend WithEvents Label1 As Label
    Friend WithEvents lista As DataGridView
    Friend WithEvents TabControl1 As TabControl
    Friend WithEvents TabPageIdentificacao As TabPage
    Friend WithEvents TabPageProfissionais As TabPage
    Friend WithEvents profissionais As DataGridView
    Friend WithEvents respostas As TextBox
    Friend WithEvents aviso As Label
    Friend WithEvents TabPageVigSanitaria As TabPage
    Friend WithEvents TabPageAtividades As TabPage
    Friend WithEvents TabPageCaracterizacao As TabPage
    Friend WithEvents TabPageInstFisicas As TabPage
    Friend WithEvents TabPageServEspec As TabPage
    Friend WithEvents TabPageEquipamentos As TabPage
    Private ocupado As Boolean
    Friend WithEvents historico As DataGridView
    Friend WithEvents TabPageHistorico As TabPage
    Friend WithEvents TabControl2 As TabControl
    Friend WithEvents TabPage1 As TabPage
    Friend WithEvents TabPage2 As TabPage
    Friend WithEvents btBuscarMovimento As Button
    Friend WithEvents dgMovimentos As DataGridView
    Friend WithEvents TabControl3 As TabControl
    Friend WithEvents TabPage3 As TabPage
    Friend WithEvents btSalvarMovimento As Button
    Friend WithEvents GroupBox3 As GroupBox
    Friend WithEvents Label9 As Label
    Friend WithEvents NumericOutros As NumericUpDown
    Friend WithEvents Label10 As Label
    Friend WithEvents NumericHosp As NumericUpDown
    Friend WithEvents Label11 As Label
    Friend WithEvents numericAMB As NumericUpDown
    Friend WithEvents ComboBox1 As ComboBox
    Friend WithEvents Label8 As Label
    Friend WithEvents cbFormaContratoEstab As ComboBox
    Friend WithEvents Label252 As Label
    Friend WithEvents Label6 As Label
    Friend WithEvents cbcbFormaContratoEmpreg As ComboBox
    Friend WithEvents cbDetalhamento As ComboBox
    Friend WithEvents Label7 As Label
    Friend WithEvents GroupBox2 As GroupBox
    Friend WithEvents Label5 As Label
    Friend WithEvents cbNovaEquipe As ComboBox
    Friend WithEvents Label4 As Label
    Friend WithEvents cbEquipeAtual As ComboBox
    Friend WithEvents DateTimePicker1 As DateTimePicker
    Friend WithEvents Label3 As Label
    Friend WithEvents GroupBox1 As GroupBox
    Friend WithEvents tbNome As TextBox
    Friend WithEvents Label2 As Label
    Friend WithEvents mtbCPF As MaskedTextBox
    Friend WithEvents tbCPF As Label
    Friend WithEvents TabPage4 As TabPage
    Friend WithEvents historicoMovimentos As DataGridView
    Friend WithEvents tbConselho As TextBox
    Friend WithEvents Label12 As Label
    Private ReadOnly tabelasDados As New Dictionary(Of SecaoDados, TableLayoutPanel)

    Private Enum SecaoDados
        Identificacao
        VigilanciaSanitaria
        Atividades
        Caracterizacao
        InstalacoesFisicas
        ServicosEspecializados
        Equipamentos
    End Enum

    Private NotInheritable Class CampoExibicao
        Public Property Secao As SecaoDados
        Public Property Caminho As String
        Public Property Rotulo As String
        Public Property Valor As String
        Public Property EhRejeito As Boolean
    End Class

    Public Sub New()
        InitializeComponent()

        Text = "Solicitações CNES recebidas"
        StartPosition = FormStartPosition.CenterParent
        ' O tamanho do formulário é controlado exclusivamente pelo Designer.
        ' Não redimensionar em tempo de execução.

        ConfigurarAbasDados()
        Colunas(lista, "Protocolo", "Recebido em", "Unidade", "Contato", "Telefone")
        Colunas(historico, "Protocolo", "Recebido em", "Unidade", "Contato", "Telefone")
        ConfigurarColunasDeControle(lista, False)
        ConfigurarColunasDeControle(historico, False)
        PrepararGradeComStatus(lista)
        PrepararGradeComStatus(historico)
        lista.EditMode = DataGridViewEditMode.EditOnEnter
        historico.EditMode = DataGridViewEditMode.EditOnEnter
        Colunas(profissionais, "CPF", "Nome completo", "CBO", "Conselho", "Horas", "Estabelecimento", "Empregador", "Detalhamento", "CNPJ empregador")
        ConfigurarGridMovimentos()
        ConfigurarGridHistoricoMovimentos()
        CarregarCombosMovimentacao()
        LimparCamposMovimentacao()

        AddHandler atualizar.Click, AddressOf Buscar
        AddHandler btBuscarMovimento.Click, AddressOf BuscarMovimentacoes
        AddHandler btSalvarMovimento.Click, AddressOf SalvarMovimento
        AddHandler dgMovimentos.CellClick, AddressOf MovimentoCellClick
        AddHandler dgMovimentos.CurrentCellDirtyStateChanged, AddressOf ListaCurrentCellDirtyStateChanged
        AddHandler historicoMovimentos.CellClick, AddressOf MovimentoCellClick
        AddHandler historicoMovimentos.CurrentCellDirtyStateChanged, AddressOf ListaCurrentCellDirtyStateChanged
        AddHandler cbFormaContratoEstab.SelectionChangeCommitted, AddressOf MovimentoContratoEstabChanged
        AddHandler cbcbFormaContratoEmpreg.SelectionChangeCommitted, AddressOf MovimentoContratoEmpregChanged
        AddHandler lista.CellClick, AddressOf GradeCellClick
        AddHandler historico.CellClick, AddressOf GradeCellClick
        AddHandler lista.CurrentCellDirtyStateChanged, AddressOf ListaCurrentCellDirtyStateChanged
        AddHandler historico.CurrentCellDirtyStateChanged, AddressOf ListaCurrentCellDirtyStateChanged
        AddHandler lista.CellValueChanged, AddressOf ListaCellValueChanged
        AddHandler historico.CellValueChanged, AddressOf ListaCellValueChanged
        AddHandler dgMovimentos.CellValueChanged, AddressOf MovimentoCellValueChanged
        AddHandler historicoMovimentos.CellValueChanged, AddressOf MovimentoCellValueChanged
        AddHandler lista.SelectionChanged, AddressOf GradeSelectionChanged
        AddHandler historico.SelectionChanged, AddressOf GradeSelectionChanged
        AddHandler filtros.TextChanged, Sub(s, e) Filtrar()
        AddHandler FormClosed, Sub(s, e) tempoVida.Cancel()
    End Sub

    Private Sub ConfigurarColunasDeControle(g As DataGridView, adicionarExcluir As Boolean)
        Dim status As New DataGridViewComboBoxColumn With {
            .Name = "colStatus",
            .HeaderText = "Status",
            .MinimumWidth = 120,
            .FlatStyle = FlatStyle.Flat,
            .DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
            .SortMode = DataGridViewColumnSortMode.NotSortable
        }
        status.Items.AddRange(StatusDisponiveis.Cast(Of Object)().ToArray())
        g.Columns.Add(status)

        If adicionarExcluir Then
            Dim excluir As New DataGridViewButtonColumn With {
                .Name = "colExcluir",
                .HeaderText = "",
                .Text = "Excluir",
                .UseColumnTextForButtonValue = True,
                .MinimumWidth = 55,
                .Width = 55,
                .AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                .SortMode = DataGridViewColumnSortMode.NotSortable
            }
            g.Columns.Add(excluir)
        End If
    End Sub

    Private Sub PrepararGradeComStatus(g As DataGridView)
        g.ReadOnly = False
        For Each coluna As DataGridViewColumn In g.Columns
            coluna.ReadOnly = True
        Next
        g.Columns("colStatus").ReadOnly = False
    End Sub

    Private Sub GradeCellClick(sender As Object, e As DataGridViewCellEventArgs)
        Dim g = TryCast(sender, DataGridView)
        If g Is Nothing OrElse e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return

        Dim coluna = g.Columns(e.ColumnIndex).Name
        If coluna <> "colStatus" AndAlso coluna <> "colExcluir" Then Detalhar(sender, e)
    End Sub

    Private Sub GradeSelectionChanged(sender As Object, e As EventArgs)
        Dim g = TryCast(sender, DataGridView)
        If g Is Nothing OrElse g.CurrentCell Is Nothing Then Return

        ' A seleção no histórico não deve apagar o detalhe que já está aberto.
        ' O carregamento do registro continua sendo feito pelo CellClick.
        If ReferenceEquals(g, historico) Then Return

        Dim coluna = g.CurrentCell.OwningColumn
        If coluna IsNot Nothing AndAlso (coluna.Name = "colStatus" OrElse coluna.Name = "colExcluir") Then Return
        LimparDetalhes(False)
    End Sub

    Private Sub ListaCurrentCellDirtyStateChanged(sender As Object, e As EventArgs)
        Dim g = TryCast(sender, DataGridView)
        If g IsNot Nothing AndAlso g.IsCurrentCellDirty AndAlso TypeOf g.CurrentCell Is DataGridViewComboBoxCell Then
            g.CommitEdit(DataGridViewDataErrorContexts.Commit)
        End If
    End Sub

    Private Sub ListaCellValueChanged(sender As Object, e As DataGridViewCellEventArgs)
        Dim g = TryCast(sender, DataGridView)
        If g Is Nothing Then Return
        If atualizandoStatus OrElse e.RowIndex < 0 OrElse e.ColumnIndex < 0 OrElse
           g.Columns(e.ColumnIndex).Name <> "colStatus" Then Return

        Dim item = TryCast(g.Rows(e.RowIndex).Tag, CnesSolicitacao)
        If item Is Nothing Then Return

        Dim novoStatus = Convert.ToString(g.Rows(e.RowIndex).Cells("colStatus").Value)
        If String.IsNullOrWhiteSpace(novoStatus) Then Return

        Dim statusAnterior = If(statusPorProtocolo.ContainsKey(item.Protocolo), statusPorProtocolo(item.Protocolo), "PENDENTE")
        Try
            If novoStatus.Equals("EXCLUIDO", StringComparison.OrdinalIgnoreCase) Then
                Dim confirmacao = MessageBox.Show(
                    "Deseja apagar definitivamente esta solicitação do banco de dados?" &
                    Environment.NewLine & Environment.NewLine &
                    "Protocolo: " & item.Protocolo &
                    Environment.NewLine & Environment.NewLine &
                    "A solicitação original da planilha não será alterada." &
                    Environment.NewLine &
                    "Esta ação não poderá ser desfeita.",
                    "Excluir solicitação definitivamente",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning)

                If confirmacao <> DialogResult.Yes Then
                    atualizandoStatus = True
                    g.Rows(e.RowIndex).Cells("colStatus").Value = statusAnterior
                    atualizandoStatus = False
                    Return
                End If

                cadastroStatus.ExcluirSolicitacaoDefinitivamente(item.Protocolo)
                statusPorProtocolo.Remove(item.Protocolo)
                itens.RemoveAll(Function(solicitacao) solicitacao IsNot Nothing AndAlso
                    solicitacao.Protocolo.Equals(item.Protocolo, StringComparison.OrdinalIgnoreCase))
                Filtrar()
                aviso.Text = "Solicitação excluída definitivamente do banco de dados."
                Return
            End If

            cadastroStatus.AtualizarStatusManual(item.Protocolo, novoStatus, Environment.UserName)
            statusPorProtocolo(item.Protocolo) = novoStatus
            If Not IsDisposed Then
                BeginInvoke(New MethodInvoker(AddressOf Filtrar))
            End If
        Catch ex As Exception
            atualizandoStatus = True
            g.Rows(e.RowIndex).Cells("colStatus").Value = statusAnterior
            atualizandoStatus = False
            MessageBox.Show("Não foi possível atualizar o status no banco cnes." & Environment.NewLine & Environment.NewLine & ex.Message,
                            "Status da solicitação", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub ListaCellContentClick(sender As Object, e As DataGridViewCellEventArgs)
        Dim g = TryCast(sender, DataGridView)
        If g Is Nothing OrElse e.RowIndex < 0 OrElse e.ColumnIndex < 0 OrElse g.Columns(e.ColumnIndex).Name <> "colExcluir" Then Return

        Dim item = TryCast(g.Rows(e.RowIndex).Tag, CnesSolicitacao)
        If item Is Nothing Then Return

        Dim confirmacao = MessageBox.Show(
            "Excluir o controle desta solicitação do banco cnes?" & Environment.NewLine & Environment.NewLine &
            "A solicitação original na planilha não será alterada.",
            "Confirmar exclusão", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
        If confirmacao <> DialogResult.Yes Then Return

        Try
            cadastroStatus.Excluir(item.Protocolo)
            statusPorProtocolo(item.Protocolo) = "EXCLUIDO"
            Filtrar()
        Catch ex As Exception
            MessageBox.Show("Não foi possível excluir o controle no banco cnes." & Environment.NewLine & Environment.NewLine & ex.Message,
                            "Excluir solicitação", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Shared Function Grade() As DataGridView
        Return New DataGridView With {.Dock = DockStyle.Fill, .ReadOnly = True, .AllowUserToAddRows = False,
            .AllowUserToDeleteRows = False, .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect, .MultiSelect = False, .RowHeadersVisible = False}
    End Function

    Private Shared Sub Colunas(g As DataGridView, ParamArray rotulos() As String)
        For Each rotulo In rotulos
            g.Columns.Add(New DataGridViewTextBoxColumn With {.HeaderText = rotulo, .MinimumWidth = 62,
                .SortMode = DataGridViewColumnSortMode.NotSortable})
        Next
    End Sub

    Private Sub LimparDetalhes(Optional selecionarIdentificacao As Boolean = True)
        For Each tabela In tabelasDados.Values
            For Each controle As Control In tabela.Controls.Cast(Of Control)().ToList()
                tabela.Controls.Remove(controle)
                controle.Dispose()
            Next
            tabela.RowStyles.Clear()
            tabela.RowCount = 0
        Next
        profissionais.Rows.Clear()
        If selecionarIdentificacao Then TabControl1.SelectedIndex = 0
    End Sub

    Private Sub ConfigurarAbasDados()
        ' O TextBox antigo permanece declarado para preservar o formulário,
        ' mas não será mais usado para exibir o JSON bruto na identificação.
        TabPageIdentificacao.Controls.Remove(respostas)
        respostas.Visible = False

        AdicionarTabelaNaAba(SecaoDados.Identificacao, TabPageIdentificacao)
        AdicionarTabelaNaAba(SecaoDados.VigilanciaSanitaria, TabPageVigSanitaria)
        AdicionarTabelaNaAba(SecaoDados.Atividades, TabPageAtividades)
        AdicionarTabelaNaAba(SecaoDados.Caracterizacao, TabPageCaracterizacao)
        AdicionarTabelaNaAba(SecaoDados.InstalacoesFisicas, TabPageInstFisicas)
        AdicionarTabelaNaAba(SecaoDados.ServicosEspecializados, TabPageServEspec)
        AdicionarTabelaNaAba(SecaoDados.Equipamentos, TabPageEquipamentos)
    End Sub

    Private Sub AdicionarTabelaNaAba(secao As SecaoDados, pagina As TabPage)
        Dim hospedeiro As New Panel With {
            .Dock = DockStyle.Fill,
            .AutoScroll = True,
            .BackColor = Color.White,
            .Padding = New Padding(6)
        }
        Dim tabela As New TableLayoutPanel With {
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .ColumnCount = 2,
            .Dock = DockStyle.Top,
            .GrowStyle = TableLayoutPanelGrowStyle.AddRows,
            .Padding = New Padding(0)
        }
        tabela.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 28.0F))
        tabela.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 72.0F))
        hospedeiro.Controls.Add(tabela)
        pagina.Controls.Add(hospedeiro)
        tabelasDados(secao) = tabela
    End Sub

    Private Sub AdicionarCampo(secao As SecaoDados, rotulo As String, valor As String)
        Dim tabela = tabelasDados(secao)
        Dim linha As Integer = tabela.RowCount
        tabela.RowCount += 1
        tabela.RowStyles.Add(New RowStyle(SizeType.AutoSize))

        Dim label As New Label With {
            .AutoSize = True,
            .Dock = DockStyle.Fill,
            .Padding = New Padding(4, 6, 4, 4),
            .Text = rotulo & ":",
            .TextAlign = ContentAlignment.MiddleLeft
        }
        Dim texto As String = If(String.IsNullOrWhiteSpace(valor), "Não informado", FormatarValorExibicao(valor.Trim()))
        Dim caixa As New TextBox With {
            .BackColor = Color.White,
            .BorderStyle = BorderStyle.FixedSingle,
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .ScrollBars = ScrollBars.Vertical,
            .Text = texto,
            .WordWrap = True,
            .Multiline = texto.Contains(Environment.NewLine) OrElse texto.Length > 100,
            .Height = If(texto.Contains(Environment.NewLine) OrElse texto.Length > 100, 42, 24)
        }
        tabela.Controls.Add(label, 0, linha)
        tabela.Controls.Add(caixa, 1, linha)
    End Sub

    Private Shared Function FormatarValorExibicao(valor As String) As String
        If String.IsNullOrWhiteSpace(valor) OrElse valor = "Não informado" OrElse valor = "Nenhum" Then
            Return valor
        End If

        Try
            Dim token = JToken.Parse(valor)
            Dim partes As New List(Of String)
            ExtrairValoresExibicao(token, partes)

            If partes.Count > 0 Then
                Return String.Join(Environment.NewLine, partes.Where(Function(p) Not String.IsNullOrWhiteSpace(p)).Distinct())
            End If
        Catch ex As JsonReaderException
            ' A resposta é texto comum; nesse caso ela deve ser exibida sem alteração.
        End Try

        Return valor
    End Function

    Private Shared Sub ExtrairValoresExibicao(token As JToken, partes As List(Of String))
        If token Is Nothing OrElse token.Type = JTokenType.Null Then Return

        Select Case token.Type
            Case JTokenType.Array
                For Each item In token.Children()
                    ExtrairValoresExibicao(item, partes)
                Next

            Case JTokenType.Object
                For Each propriedade As JProperty In token.Children(Of JProperty)()
                    Dim valores As New List(Of String)
                    ExtrairValoresExibicao(propriedade.Value, valores)

                    If valores.Count = 0 Then Continue For

                    ' Índices numéricos são apenas agrupadores internos do
                    ' JSON. Os códigos/nomes das opções são os valores úteis.
                    If Regex.IsMatch(propriedade.Name, "^\d+$") Then
                        partes.AddRange(valores)
                    Else
                        partes.Add(propriedade.Name & ": " & String.Join(", ", valores))
                    End If
                Next

            Case Else
                partes.Add(token.ToString())
        End Select
    End Sub

    Private Sub PreencherDados(item As CnesSolicitacao, detalhe As CnesDetalhe)
        Dim campos = ExtrairCampos(detalhe.Respostas)
        Dim usados As New HashSet(Of CampoExibicao)

        PreencherIdentificacao(item, detalhe, campos, usados)
        PreencherVigilanciaSanitaria(campos, usados)
        PreencherAtividades(campos, usados)
        PreencherCaracterizacao(campos, usados)
        PreencherInstalacoesFisicas(campos, usados)
        PreencherServicosEspecializados(campos, usados)

        ' Os campos reconhecidos como identificação já foram colocados na
        ' ordem do formulário público. Os demais campos seguem para suas abas.
        For Each campo In campos.Where(Function(c) Not CampoJaRepresentado(c, usados) AndAlso
                                                   Not CampoNaoExibido(c) AndAlso
                                                   c.Secao <> SecaoDados.Identificacao).
            OrderBy(Function(c) If(c.EhRejeito, 1, 0)).ThenBy(Function(c) c.Caminho)
            AdicionarCampo(campo.Secao, campo.Rotulo, campo.Valor)
        Next

        For Each prof In detalhe.Profissionais
            profissionais.Rows.Add(FormatarProfissionalParaGrid(prof))
        Next
    End Sub

    Private Function FormatarProfissionalParaGrid(profissional As String()) As Object()
        Dim valores = profissional.Cast(Of Object)().ToArray()
        If profissional.Length < 8 Then Return valores

        Dim codigoEstabelecimento = profissional(5).Trim()
        Dim codigoEmpregador = profissional(6).Trim()
        Dim codigoDetalhamento = profissional(7).Trim()

        valores(2) = ObterDescricaoCboProfissional(profissional(2))
        valores(5) = ObterDescricaoEstabelecimento(codigoEstabelecimento)
        valores(6) = ObterDescricaoEmpregador(codigoEstabelecimento, codigoEmpregador)
        valores(7) = ObterDescricaoDetalhamento(codigoEstabelecimento, codigoEmpregador, codigoDetalhamento)
        Return valores
    End Function

    Private Function ObterDescricaoCboProfissional(valor As String) As String
        Dim original = If(valor, String.Empty).Trim()
        Dim correspondencia = Regex.Match(original, "^\d+")
        If Not correspondencia.Success Then Return original

        Dim codigo = correspondencia.Value
        If descricoesCboProfissionais.ContainsKey(codigo) Then Return descricoesCboProfissionais(codigo)

        Try
            Dim tabela = CnesFirebird.ConsultarCBOS()
            For Each linha As DataRow In tabela.Rows
                Dim codigoLinha = Convert.ToString(linha("COD_CBO")).Trim()
                If codigoLinha.Equals(codigo, StringComparison.OrdinalIgnoreCase) Then
                    Dim descricao = Convert.ToString(linha("DESCRICAO")).Trim()
                    descricoesCboProfissionais(codigo) = descricao
                    Return If(String.IsNullOrWhiteSpace(descricao), original, descricao)
                End If
            Next
        Catch
            ' Mantém o código se o Firebird estiver indisponível.
        End Try

        Return original
    End Function

    Private Function ObterDescricaoEstabelecimento(codigo As String) As String
        Dim chave = If(codigo, String.Empty).Trim()
        If String.IsNullOrWhiteSpace(chave) Then Return chave
        If descricoesEstabelecimento.ContainsKey(chave) Then Return descricoesEstabelecimento(chave)

        Try
            Dim tabela = CnesFirebird.ConsultarFormasContratacaoEstabelecimento()
            For Each linha As DataRow In tabela.Rows
                If CodigosVinculoIguais(Convert.ToString(linha("CODIGO")), chave) Then
                    Dim descricao = Convert.ToString(linha("DESCRICAO")).Trim()
                    descricoesEstabelecimento(chave) = descricao
                    Return If(String.IsNullOrWhiteSpace(descricao), chave, descricao)
                End If
            Next
        Catch
            ' Mantém o código se o Firebird estiver indisponível.
        End Try

        Return chave
    End Function

    Private Function ObterDescricaoEmpregador(codigoEstabelecimento As String, codigo As String) As String
        Dim estabelecimento = If(codigoEstabelecimento, String.Empty).Trim()
        Dim empregador = If(codigo, String.Empty).Trim()
        Dim chave = estabelecimento & "|" & empregador
        If String.IsNullOrWhiteSpace(empregador) Then Return empregador
        If descricoesEmpregador.ContainsKey(chave) Then Return descricoesEmpregador(chave)

        Try
            Dim tabela = CnesFirebird.ConsultarFormasContratacaoEmpregador(estabelecimento)
            For Each linha As DataRow In tabela.Rows
                If CodigosVinculoIguais(Convert.ToString(linha("CODIGO")), empregador) Then
                    Dim descricao = Convert.ToString(linha("DESCRICAO")).Trim()
                    descricoesEmpregador(chave) = descricao
                    Return If(String.IsNullOrWhiteSpace(descricao), empregador, descricao)
                End If
            Next
        Catch
        End Try

        Return empregador
    End Function

    Private Function ObterDescricaoDetalhamento(codigoEstabelecimento As String,
                                                 codigoEmpregador As String,
                                                 codigo As String) As String
        Dim estabelecimento = If(codigoEstabelecimento, String.Empty).Trim()
        Dim empregador = If(codigoEmpregador, String.Empty).Trim()
        Dim detalhamento = If(codigo, String.Empty).Trim()
        Dim chave = estabelecimento & "|" & empregador & "|" & detalhamento
        If String.IsNullOrWhiteSpace(detalhamento) Then Return detalhamento
        If descricoesDetalhamento.ContainsKey(chave) Then Return descricoesDetalhamento(chave)

        Try
            Dim tabela = CnesFirebird.ConsultarDetalhamentosVinculo(estabelecimento, empregador)
            Dim codigoCompleto = SomenteDigitosVinculo(estabelecimento).PadLeft(2, "0"c) &
                                 SomenteDigitosVinculo(empregador).PadLeft(2, "0"c) &
                                 SomenteDigitosVinculo(detalhamento).PadLeft(2, "0"c)
            For Each linha As DataRow In tabela.Rows
                Dim codigoLinha = Convert.ToString(linha("CODIGO")).Trim()
                If CodigosVinculoIguais(codigoLinha, detalhamento) OrElse codigoLinha = codigoCompleto Then
                    Dim descricao = Convert.ToString(linha("DESCRICAO")).Trim()
                    descricoesDetalhamento(chave) = descricao
                    Return If(String.IsNullOrWhiteSpace(descricao), detalhamento, descricao)
                End If
            Next
        Catch
        End Try

        Return detalhamento
    End Function

    Private Shared Function CodigosVinculoIguais(primeiro As String, segundo As String) As Boolean
        Return SomenteDigitosVinculo(primeiro).PadLeft(2, "0"c).Equals(
            SomenteDigitosVinculo(segundo).PadLeft(2, "0"c), StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function SomenteDigitosVinculo(valor As String) As String
        Return New String(If(valor, String.Empty).Where(AddressOf Char.IsDigit).ToArray())
    End Function

    Private Sub PreencherIdentificacao(item As CnesSolicitacao,
                                       detalhe As CnesDetalhe,
                                       campos As List(Of CampoExibicao),
                                       usados As HashSet(Of CampoExibicao))
        AdicionarCampo(SecaoDados.Identificacao, "CPF ou CNPJ", ValorCampo(campos, usados, detalhe.Documento,
            "cpf ou cnpj", "cpf cnpj", "cpf", "cnpj", "documento da unidade", "documento"))
        AdicionarCampo(SecaoDados.Identificacao, "Tipo de estabelecimento", ValorCampo(campos, usados, "",
            "tipo de estabelecimento", "tipo estabelecimento", "tipo do estabelecimento"))
        AdicionarCampo(SecaoDados.Identificacao, "Razão social", ValorCampo(campos, usados, "",
            "razao social", "razao"))
        AdicionarCampo(SecaoDados.Identificacao, "Nome fantasia", ValorCampo(campos, usados, "",
            "nome fantasia", "fantasia"))
        AdicionarCampo(SecaoDados.Identificacao, "Logradouro", ValorCampo(campos, usados, detalhe.Endereco,
            "logradouro", "endereco da unidade", "endereco unidade", "endereco"))
        AdicionarCampo(SecaoDados.Identificacao, "Número", ValorCampo(campos, usados, "",
            "numero", "numero do endereco"))
        AdicionarCampo(SecaoDados.Identificacao, "Bairro", ValorCampo(campos, usados, "", "bairro"))
        AdicionarCampo(SecaoDados.Identificacao, "CEP da unidade", ValorCampo(campos, usados, "",
            "cep da unidade", "cep", "codigo postal"))
        AdicionarCampo(SecaoDados.Identificacao, "Complemento", ValorCampo(campos, usados, "",
            "complemento", "sala bloco andar"))
        AdicionarCampo(SecaoDados.Identificacao, "Telefone", ValorCampo(campos, usados, "",
            "telefone", "celular", "fone"))
        AdicionarCampo(SecaoDados.Identificacao, "E-mail", ValorCampo(campos, usados, "",
            "email", "e mail"))
        AdicionarCampo(SecaoDados.Identificacao, "Pessoa de contato", ValorCampo(campos, usados, "",
            "nome da pessoa de contato para esta solicitacao", "pessoa de contato", "nome do contato", "contato"))

        ' Os metadados da solicitação ficam depois dos campos do formulário,
        ' para não misturar protocolo com os dados que serão transcritos no CNES.
        AdicionarCampo(SecaoDados.Identificacao, "Unidade da solicitação", item.Unidade)
        AdicionarCampo(SecaoDados.Identificacao, "Protocolo", item.Protocolo)
        AdicionarCampo(SecaoDados.Identificacao, "Recebido em", item.Recebido)
    End Sub

    Private Sub PreencherVigilanciaSanitaria(campos As List(Of CampoExibicao),
                                              usados As HashSet(Of CampoExibicao))
        AdicionarCampo(SecaoDados.VigilanciaSanitaria, "Tipo de licenciamento sanitário",
            ValorCampo(campos, usados, "",
                "tipo de licenciamento sanitario",
                "licenciamento sanitario"))
        AdicionarCampo(SecaoDados.VigilanciaSanitaria, "Data de expedição do alvará",
            FormatarDataBr(ValorCampo(campos, usados, "",
                "data de expedicao do alvara",
                "data expedicao alvara",
                "expedicao do alvara")))
        AdicionarCampo(SecaoDados.VigilanciaSanitaria, "Data de validade do alvará",
            FormatarDataBr(ValorCampo(campos, usados, "",
                "data de validade do alvara",
                "data validade alvara",
                "validade do alvara")))
        AdicionarCampo(SecaoDados.VigilanciaSanitaria, "Número do documento (alvará ou licença sanitária)",
            ValorCampo(campos, usados, "",
                "numero do documento alvara ou licenca sanitaria",
                "numero do documento",
                "numero alvara",
                "numero licenca sanitaria"))
        AdicionarCampo(SecaoDados.VigilanciaSanitaria, "Vigilância Sanitária emissora",
            ValorCampo(campos, usados, "",
                "vigilancia sanitaria emissora",
                "vigilancia sanitaria",
                "orgao emissor vigilancia sanitaria"))
    End Sub

    Private Sub PreencherAtividades(campos As List(Of CampoExibicao),
                                    usados As HashSet(Of CampoExibicao))
        AdicionarCampo(SecaoDados.Atividades, "Grupo da atividade principal",
            ValorCampo(campos, usados, "",
                "grupo da atividade principal",
                "grupo atividade principal"))
        AdicionarCampo(SecaoDados.Atividades, "Atividade principal",
            ValorCampo(campos, usados, "",
                "atividade principal"))
        AdicionarCampo(SecaoDados.Atividades, "Grupo da atividade secundária",
            ValorCampo(campos, usados, "",
                "grupo da atividade secundaria",
                "grupo atividade secundaria"))
        AdicionarCampo(SecaoDados.Atividades, "Atividade secundária",
            ValorCampo(campos, usados, "",
                "atividade secundaria"))
    End Sub

    Private Sub PreencherCaracterizacao(campos As List(Of CampoExibicao),
                                         usados As HashSet(Of CampoExibicao))
        AdicionarCampo(SecaoDados.Caracterizacao, "Atividade de ensino e pesquisa",
            ValorCampo(campos, usados, "",
                "atividade de ensino e pesquisa"))
        AdicionarCampo(SecaoDados.Caracterizacao, "Tipo",
            ValorCampo(campos, usados, "", "tipo"))
        AdicionarCampo(SecaoDados.Caracterizacao, "Gestão",
            ValorCampo(campos, usados, "", "gestao"))
        AdicionarCampo(SecaoDados.Caracterizacao, "Nível de atenção",
            ValorCampo(campos, usados, "", "nivel de atencao"))
        AdicionarCampo(SecaoDados.Caracterizacao, "Fluxo de clientela",
            ValorCampo(campos, usados, "", "fluxo de clientela"))

        PreencherAtendimentoConvenio(campos, usados)

        ' Os itens de atendimento por convênio são respostas independentes
        ' no formulário. Eles permanecem visíveis no restante da aba, na
        ' ordem recebida, para preservar cada combinação de modalidade e tipo.

        AdicionarCampo(SecaoDados.Caracterizacao, "Turno de atendimento",
            ValorCampo(campos, usados, "", "turno de atendimento"))
        AdicionarCampo(SecaoDados.Caracterizacao, "Horário de funcionamento por dia da semana",
            ValorCampo(campos, usados, "",
                "horario de funcionamento por dia da semana"))
        AdicionarCampo(SecaoDados.Caracterizacao, "Horário de funcionamento",
            ValorCampo(campos, usados, "",
                "horario de abertura e fechamento",
                "horario de funcionamento",
                "horario de abertura"))
        AdicionarCampo(SecaoDados.Caracterizacao, "Possui contrato ou convênio formalizado com o SUS?",
            ValorCampo(campos, usados, "",
                "possui contrato ou convenio formalizado com o sus",
                "contrato ou convenio formalizado com o sus"))
    End Sub

    Private Sub PreencherAtendimentoConvenio(campos As List(Of CampoExibicao),
                                              usados As HashSet(Of CampoExibicao))
        Dim resposta = ValorCampo(campos, usados, "", "atendimento prestado por convenio")
        If String.IsNullOrWhiteSpace(resposta) OrElse resposta = "Não informado" OrElse resposta = "Nenhum" Then Return

        AdicionarCampoAtendimentoConvenio(resposta)
    End Sub

    Private Sub AdicionarCampoAtendimentoConvenio(valor As String)
        Dim tabela = tabelasDados(SecaoDados.Caracterizacao)
        Dim linha As Integer = tabela.RowCount
        tabela.RowCount += 1
        tabela.RowStyles.Add(New RowStyle(SizeType.AutoSize))

        Dim label As New Label With {
            .AutoSize = True,
            .Dock = DockStyle.Fill,
            .Padding = New Padding(4, 6, 4, 4),
            .Text = "Atendimento prestado por convênio:",
            .TextAlign = ContentAlignment.MiddleLeft
        }

        Dim texto = FormatarAtendimentoConvenio(valor)
        Dim linhas = texto.Split({Environment.NewLine}, StringSplitOptions.None)
        Dim caixa As New RichTextBox With {
            .BackColor = Color.White,
            .BorderStyle = BorderStyle.FixedSingle,
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .ScrollBars = RichTextBoxScrollBars.None,
            .DetectUrls = False,
            .WordWrap = True,
            .Height = Math.Max(28, linhas.Length * 20 + 8)
        }

        Using fonteNegrito As New Font(caixa.Font, FontStyle.Bold)
            For indice = 0 To linhas.Length - 1
                Dim item = linhas(indice)
                Dim inicio = caixa.TextLength
                caixa.AppendText(item)
                If indice < linhas.Length - 1 Then caixa.AppendText(Environment.NewLine)
                caixa.Select(inicio, item.Length)
                caixa.SelectionFont = If(item.StartsWith("  ", StringComparison.Ordinal), caixa.Font, fonteNegrito)
            Next
        End Using
        caixa.Select(0, 0)

        tabela.Controls.Add(label, 0, linha)
        tabela.Controls.Add(caixa, 1, linha)
    End Sub

    Private Sub PreencherServicosEspecializados(campos As List(Of CampoExibicao),
                                                 usados As HashSet(Of CampoExibicao))
        Dim fontes = campos.Where(Function(c) c.Secao = SecaoDados.ServicosEspecializados AndAlso
                                              Not usados.Contains(c) AndAlso
                                              Not String.IsNullOrWhiteSpace(c.Valor) AndAlso
                                              c.Valor <> "Não informado" AndAlso c.Valor <> "Nenhum" AndAlso
                                              RespostaEstruturadaDeServico(c.Valor)).ToList()
        If fontes.Count = 0 Then Return

        Dim blocos As New List(Of String)
        For Each fonte In fontes
            Dim bloco = FormatarServicosEspecializados(fonte.Valor)
            If Not String.IsNullOrWhiteSpace(bloco) Then blocos.Add(bloco)
            usados.Add(fonte)
        Next

        If blocos.Count = 0 Then Return
        AdicionarCampoServicosEspecializados(String.Join(Environment.NewLine & Environment.NewLine, blocos))
    End Sub

    Private Sub AdicionarCampoServicosEspecializados(texto As String)
        Dim tabela = tabelasDados(SecaoDados.ServicosEspecializados)
        Dim linha As Integer = tabela.RowCount
        tabela.RowCount += 1
        tabela.RowStyles.Add(New RowStyle(SizeType.AutoSize))

        Dim label As New Label With {
            .AutoSize = True,
            .Dock = DockStyle.Fill,
            .Padding = New Padding(4, 6, 4, 4),
            .Text = "Serviços especializados:",
            .TextAlign = ContentAlignment.MiddleLeft
        }

        Dim linhas = texto.Split({Environment.NewLine}, StringSplitOptions.None)
        Dim caixa As New RichTextBox With {
            .BackColor = Color.White,
            .BorderStyle = BorderStyle.FixedSingle,
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .ScrollBars = RichTextBoxScrollBars.None,
            .DetectUrls = False,
            .WordWrap = True,
            .Height = Math.Max(42, linhas.Length * 20 + 8)
        }

        Using fonteNegrito As New Font(caixa.Font, FontStyle.Bold)
            For indice = 0 To linhas.Length - 1
                Dim item = linhas(indice)
                Dim inicio = caixa.TextLength
                caixa.AppendText(item)
                If indice < linhas.Length - 1 Then caixa.AppendText(Environment.NewLine)
                caixa.Select(inicio, item.Length)
                If item.StartsWith("Serviço:", StringComparison.Ordinal) OrElse
                   item.StartsWith("Classificação:", StringComparison.Ordinal) OrElse
                   item.StartsWith("Modalidades de atendimento", StringComparison.Ordinal) Then
                    caixa.SelectionFont = fonteNegrito
                Else
                    caixa.SelectionFont = caixa.Font
                End If
            Next
        End Using
        caixa.Select(0, 0)

        tabela.Controls.Add(label, 0, linha)
        tabela.Controls.Add(caixa, 1, linha)
    End Sub

    Private Shared Function RespostaEstruturadaDeServico(valor As String) As Boolean
        Dim texto = valor.Trim()
        Return texto.StartsWith("[", StringComparison.Ordinal) OrElse
               texto.StartsWith("{", StringComparison.Ordinal) OrElse
               Regex.IsMatch(texto, "(^|\r?\n)\s*servico\s*:", RegexOptions.IgnoreCase) OrElse
               texto.IndexOf("nomeServico", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
               texto.IndexOf("Modalidades de atendimento", StringComparison.OrdinalIgnoreCase) >= 0
    End Function

    Private Shared Function FormatarServicosEspecializados(valor As String) As String
        Try
            Dim token = JToken.Parse(valor)
            Dim objetos As New List(Of JObject)
            If token.Type = JTokenType.Array Then
                For Each item In token.Children()
                    Dim objeto = TryCast(item, JObject)
                    If objeto IsNot Nothing Then objetos.Add(objeto)
                Next
            ElseIf token.Type = JTokenType.Object Then
                Dim objeto = TryCast(token, JObject)
                If objeto IsNot Nothing Then objetos.Add(objeto)
            End If

            If objetos.Count > 0 Then
                Dim blocos = objetos.Select(Function(objeto) FormatarServicoObjeto(objeto)).
                    Where(Function(bloco) Not String.IsNullOrWhiteSpace(bloco))
                Return String.Join(Environment.NewLine & Environment.NewLine, blocos)
            End If
        Catch ex As JsonReaderException
            ' Algumas respostas antigas são texto estruturado, não JSON.
        End Try

        Return FormatarServicoTexto(valor)
    End Function

    Private Shared Function FormatarServicoObjeto(objeto As JObject) As String
        Dim codigo = TextoDaPropriedade(objeto, "servico", "codigoServico")
        Dim nome = TextoDaPropriedade(objeto, "nomeServico", "nomeServicoEspecializado")
        Dim classificacao = TextoDaPropriedade(objeto, "classificacao", "codigoClassificacao")
        Dim nomeClassificacao = TextoDaPropriedade(objeto, "nomeClassificacao")
        Dim dados = TextoDaPropriedade(objeto, "dados", "data")
        Dim linhas As New List(Of String)

        If Not String.IsNullOrWhiteSpace(codigo) OrElse Not String.IsNullOrWhiteSpace(nome) Then
            linhas.Add("Serviço: " & codigo & If(String.IsNullOrWhiteSpace(nome), "", " - " & nome))
        End If
        If Not String.IsNullOrWhiteSpace(classificacao) OrElse Not String.IsNullOrWhiteSpace(nomeClassificacao) Then
            linhas.Add("Classificação: " & classificacao & If(String.IsNullOrWhiteSpace(nomeClassificacao), "", " - " & nomeClassificacao))
        End If

        AdicionarDadosDoServico(linhas, dados)
        Return String.Join(Environment.NewLine, linhas)
    End Function

    Private Shared Function FormatarServicoTexto(valor As String) As String
        Dim blocos = Regex.Split(valor.Trim(), "(?=^\s*servico\s*:)", RegexOptions.IgnoreCase Or RegexOptions.Multiline).
            Where(Function(bloco) Not String.IsNullOrWhiteSpace(bloco)).ToList()
        If blocos.Count = 0 Then Return FormatarValorExibicao(valor)

        Dim resultado As New List(Of String)
        For Each bloco In blocos
            Dim codigo = ValorPorRotulo(bloco, "servico")
            Dim nome = ValorPorRotulo(bloco, "nomeServico")
            Dim classificacao = ValorPorRotulo(bloco, "classificacao")
            Dim nomeClassificacao = ValorPorRotulo(bloco, "nomeClassificacao")
            Dim dados = ValorPorRotulo(bloco, "dados")
            Dim linhas As New List(Of String)

            If Not String.IsNullOrWhiteSpace(codigo) OrElse Not String.IsNullOrWhiteSpace(nome) Then
                linhas.Add("Serviço: " & codigo & If(String.IsNullOrWhiteSpace(nome), "", " - " & nome))
            End If
            If Not String.IsNullOrWhiteSpace(classificacao) OrElse Not String.IsNullOrWhiteSpace(nomeClassificacao) Then
                linhas.Add("Classificação: " & classificacao & If(String.IsNullOrWhiteSpace(nomeClassificacao), "", " - " & nomeClassificacao))
            End If

            AdicionarDadosDoServico(linhas, dados)
            resultado.Add(String.Join(Environment.NewLine, linhas))
        Next

        Return String.Join(Environment.NewLine & Environment.NewLine, resultado)
    End Function

    Private Shared Sub AdicionarDadosDoServico(linhas As List(Of String), dados As String)
        If String.IsNullOrWhiteSpace(dados) Then Return

        ' Em algumas respostas o conteúdo de "dados" vem como JSON
        ' serializado dentro da própria resposta do serviço.
        Try
            Dim token = JToken.Parse(dados)
            Dim objeto = TryCast(token, JObject)
            If objeto IsNot Nothing Then
                Dim encontrouCampo As Boolean = False
                Dim proprioToken = TokenDaPropriedade(objeto,
                    "O serviço é próprio ou terceirizado?",
                    "servico proprio ou terceirizado")
                If proprioToken IsNot Nothing Then
                    Dim valoresProprio As New List(Of String)
                    ExtrairValoresExibicao(proprioToken, valoresProprio)
                    For Each valorProprio In valoresProprio
                        If Not String.IsNullOrWhiteSpace(valorProprio) Then linhas.Add(valorProprio.Trim())
                    Next
                    encontrouCampo = valoresProprio.Count > 0
                End If

                Dim modalidadesToken = TokenDaPropriedade(objeto,
                    "Modalidades de atendimento para esta classificação")
                If modalidadesToken IsNot Nothing Then
                    Dim valoresModalidades As New List(Of String)
                    ExtrairValoresExibicao(modalidadesToken, valoresModalidades)
                    If valoresModalidades.Count > 0 Then
                        linhas.Add("Modalidades de atendimento para esta classificação")
                        For Each valorModalidade In valoresModalidades
                            For Each modalidade In Regex.Split(valorModalidade, "\s*,\s*")
                                If Not String.IsNullOrWhiteSpace(modalidade) Then linhas.Add(modalidade.Trim())
                            Next
                        Next
                        encontrouCampo = True
                    End If
                End If

                If encontrouCampo Then Return
            End If
        Catch ex As JsonReaderException
            ' Continua com o tratamento de texto estruturado abaixo.
        End Try

        Dim proprio = Regex.Match(dados,
            "O\s+servi[çc]o\s+[ée]\s+pr[óo]prio\s+ou\s+terceirizado\s*\?:\s*(.*?)(?=,\s*Modalidades|$)",
            RegexOptions.IgnoreCase Or RegexOptions.Singleline)
        If proprio.Success Then linhas.Add(proprio.Groups(1).Value.Trim())

        Dim modalidades = Regex.Match(dados,
            "Modalidades\s+de\s+atendimento\s+para\s+esta\s+classifica[çc][ãa]o\s*:\s*(.*)$",
            RegexOptions.IgnoreCase Or RegexOptions.Singleline)
        If modalidades.Success Then
            linhas.Add("Modalidades de atendimento para esta classificação")
            For Each modalidade In Regex.Split(modalidades.Groups(1).Value.Trim(), "\s*,\s*")
                If Not String.IsNullOrWhiteSpace(modalidade) Then linhas.Add(modalidade.Trim())
            Next
        ElseIf Not proprio.Success Then
            linhas.Add(dados.Trim())
        End If
    End Sub

    Private Shared Function TokenDaPropriedade(objeto As JObject,
                                                ParamArray nomes As String()) As JToken
        For Each propriedade As JProperty In objeto.Properties()
            Dim nomeNormalizado = NormalizarCampo(propriedade.Name)
            For Each nome In nomes
                If nomeNormalizado = NormalizarCampo(nome) Then Return propriedade.Value
            Next
        Next
        Return Nothing
    End Function

    Private Shared Function TextoDaPropriedade(objeto As JObject, ParamArray nomes As String()) As String
        For Each propriedade As JProperty In objeto.Properties()
            Dim nomeNormalizado = NormalizarCampo(propriedade.Name)
            For Each nome In nomes
                If nomeNormalizado = NormalizarCampo(nome) Then
                    If propriedade.Value.Type = JTokenType.String Then Return propriedade.Value.ToString().Trim()
                    Return propriedade.Value.ToString(Formatting.None).Trim()
                End If
            Next
        Next
        Return String.Empty
    End Function

    Private Shared Function ValorPorRotulo(texto As String, rotulo As String) As String
        Dim encontrado = Regex.Match(texto,
            "(?im)(?:^|[,\r\n])\s*" & Regex.Escape(rotulo) & "\s*:\s*(.*?)(?=\s*,\s*(?:servico|nomeServico|classificacao|nomeClassificacao|dados)\s*:|$)",
            RegexOptions.Singleline)
        Return If(encontrado.Success, encontrado.Groups(1).Value.Trim(), String.Empty)
    End Function

    Private Shared Function FormatarAtendimentoConvenio(valor As String) As String
        Try
            Dim token = JToken.Parse(valor)
            If token.Type <> JTokenType.Object Then Return FormatarValorExibicao(valor)

            Dim modalidades() As String = {
                "01 - Internação",
                "02 - Ambulatorial",
                "03 - SADT",
                "04 - Urgência",
                "05 - Outros",
                "06 - Vigilância em saúde",
                "07 - Regulação"
            }
            Dim linhas As New List(Of String)

            For Each propriedade As JProperty In token.Children(Of JProperty)()
                Dim valores As New List(Of String)
                ExtrairValoresExibicao(propriedade.Value, valores)
                If valores.Count = 0 Then Continue For

                Dim grupo = propriedade.Name
                Dim indice As Integer
                If Integer.TryParse(propriedade.Name, indice) AndAlso indice >= 0 AndAlso indice < modalidades.Length Then
                    grupo = modalidades(indice)
                End If

                linhas.Add(RemoverCodigoConvenio(grupo))
                For Each opcao In valores.Distinct()
                    linhas.Add("  " & RemoverCodigoConvenio(opcao))
                Next
            Next

            If linhas.Count > 0 Then Return String.Join(Environment.NewLine, linhas)
        Catch ex As JsonReaderException
            ' A resposta pode ser texto simples; nesse caso o formatador geral é suficiente.
        End Try

        Return FormatarValorExibicao(valor)
    End Function

    Private Shared Function RemoverCodigoConvenio(valor As String) As String
        Return Regex.Replace(If(valor, String.Empty).Trim(), "^\s*\d+\s*-\s*", String.Empty).Trim()
    End Function

    Private Sub PreencherInstalacoesFisicas(campos As List(Of CampoExibicao),
                                             usados As HashSet(Of CampoExibicao))
        Dim camposNaOrdem() As String = {
            "Consultórios médicos – Clínicas básicas",
            "Consultórios médicos – Clínicas especializadas",
            "Consultórios médicos – Indiferenciados",
            "Outros consultórios (não médicos)",
            "Consultórios odontológicos",
            "Salas de repouso/observação – Pediátricas",
            "Leitos de repouso/observação – Pediátricos",
            "Salas de repouso/observação – Femininas",
            "Leitos de repouso/observação – Femininos",
            "Salas de repouso/observação – Masculinas",
            "Leitos de repouso/observação – Masculinos",
            "Salas de repouso/observação – Indiferenciadas",
            "Leitos de repouso/observação – Indiferenciados",
            "Salas de imunização",
            "Salas de curativo",
            "Salas de pequena cirurgia",
            "Salas de nebulização",
            "Salas de cirurgia ambulatorial",
            "Salas de enfermagem (serviços)",
            "Salas de gesso"
        }

        For Each nomeCampo In camposNaOrdem
            AdicionarCampo(SecaoDados.InstalacoesFisicas, nomeCampo,
                ValorCampo(campos, usados, "", nomeCampo))
        Next
    End Sub

    Private Shared Function CampoNaoExibido(campo As CampoExibicao) As Boolean
        If campo Is Nothing Then Return False

        Dim chave = NormalizarCampo(campo.Caminho.Split(">"c).Last())
        Return chave = "atividade de ensino e pesquisa" OrElse
               chave.StartsWith("atividade de ensino e pesquisa ", StringComparison.Ordinal) OrElse
               chave = "horario de funcionamento por dia da semana" OrElse
               chave.StartsWith("horario de funcionamento por dia da semana ", StringComparison.Ordinal) OrElse
               chave = "horario de fechamento" OrElse
               chave.StartsWith("horario de fechamento ", StringComparison.Ordinal) OrElse
               chave = "a unidade oferece servicos especializados" OrElse
               chave.StartsWith("a unidade oferece servicos especializados ", StringComparison.Ordinal)
    End Function

    Private Shared Function CampoJaRepresentado(campo As CampoExibicao,
                                                 usados As HashSet(Of CampoExibicao)) As Boolean
        If campo Is Nothing Then Return True
        If usados.Contains(campo) Then Return True

        Dim chave = NormalizarCampo(campo.Caminho.Split(">"c).Last())
        If String.IsNullOrWhiteSpace(chave) Then Return False

        Return usados.Any(Function(usado) NormalizarCampo(usado.Caminho.Split(">"c).Last()) = chave)
    End Function

    Private Shared Function FormatarDataBr(valor As String) As String
        If String.IsNullOrWhiteSpace(valor) OrElse valor = "Não informado" OrElse valor = "Nenhum" Then
            Return valor
        End If

        Dim data As DateTime
        Dim formatos() As String = {
            "yyyy-MM-dd",
            "yyyy-MM-ddTHH:mm:ss",
            "yyyy-MM-ddTHH:mm:ss.FFFFFFF",
            "yyyy-MM-ddTHH:mm:ssK",
            "dd/MM/yyyy",
            "d/M/yyyy"
        }

        If DateTime.TryParseExact(valor.Trim(), formatos, CultureInfo.InvariantCulture,
                                  DateTimeStyles.AllowWhiteSpaces, data) Then
            Return data.ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("pt-BR"))
        End If

        If DateTime.TryParse(valor.Trim(), CultureInfo.GetCultureInfo("pt-BR"),
                             DateTimeStyles.AllowWhiteSpaces, data) Then
            Return data.ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("pt-BR"))
        End If

        Return valor
    End Function

    Private Shared Function ValorCampo(campos As List(Of CampoExibicao),
                                       usados As HashSet(Of CampoExibicao),
                                       valorPadrao As String,
                                       ParamArray aliases As String()) As String
        Dim melhorPontuacao As Integer = 0

        ' Prioriza a correspondência exata. Isso evita que "atividade
        ' principal" capture o campo mais específico "grupo da atividade
        ' principal" quando o formulário acrescenta um asterisco ao rótulo.
        ' A pontuação é calculada mesmo quando a resposta está vazia, para
        ' que esses campos também sejam marcados e não voltem pelo bloco
        ' genérico como duplicados.
        For Each campo In campos
            If usados.Contains(campo) Then Continue For
            melhorPontuacao = Math.Max(melhorPontuacao, PontuacaoCorrespondencia(campo, aliases))
        Next

        If melhorPontuacao = 0 Then Return valorPadrao

        Dim encontrouValor As Boolean = False
        Dim valorEncontrado As String = valorPadrao
        For Each campo In campos
            If usados.Contains(campo) OrElse PontuacaoCorrespondencia(campo, aliases) <> melhorPontuacao Then Continue For

            usados.Add(campo)
            If Not encontrouValor AndAlso Not String.IsNullOrWhiteSpace(campo.Valor) AndAlso
               campo.Valor <> "Não informado" AndAlso campo.Valor <> "Nenhum" Then
                valorEncontrado = campo.Valor
                encontrouValor = True
            End If
        Next

        Return valorEncontrado
    End Function

    Private Shared Function PontuacaoCorrespondencia(campo As CampoExibicao,
                                                       aliases() As String) As Integer
        If campo Is Nothing Then Return 0

        Dim chave = NormalizarCampo(campo.Caminho.Split(">"c).Last())
        Dim melhorPontuacao As Integer = 0
        For Each aliaso In aliases
            Dim aliasNormalizado = NormalizarCampo(aliaso)
            If String.IsNullOrWhiteSpace(aliasNormalizado) Then Continue For

            If chave = aliasNormalizado Then
                melhorPontuacao = Math.Max(melhorPontuacao, 3)
            ElseIf chave.StartsWith(aliasNormalizado & " ", StringComparison.Ordinal) Then
                melhorPontuacao = Math.Max(melhorPontuacao, 2)
            ElseIf chave.EndsWith(" " & aliasNormalizado, StringComparison.Ordinal) Then
                melhorPontuacao = Math.Max(melhorPontuacao, 1)
            End If
        Next

        Return melhorPontuacao
    End Function

    Private Shared Function ExtrairCampos(texto As String) As List(Of CampoExibicao)
        Dim campos As New List(Of CampoExibicao)
        If String.IsNullOrWhiteSpace(texto) Then Return campos

        Try
            Dim token As JToken = JToken.Parse(texto)
            AdicionarCamposJson(campos, token, "")
        Catch ex As JsonReaderException
            campos.Add(New CampoExibicao With {
                .Secao = SecaoDados.Identificacao,
                .Caminho = "Resposta",
                .Rotulo = "Resposta recebida",
                .Valor = texto
            })
        End Try
        Return campos
    End Function

    Private Shared Sub AdicionarCamposJson(campos As List(Of CampoExibicao), token As JToken, caminho As String)
        If token Is Nothing OrElse token.Type = JTokenType.Null Then
            Dim caminhoNormalizadoNulo = Normalizar(caminho)
            campos.Add(New CampoExibicao With {
                .Secao = ClassificarSecao(caminhoNormalizadoNulo),
                .Caminho = caminho,
                .Rotulo = RotuloLegivel(caminho),
                .Valor = "Não informado",
                .EhRejeito = caminhoNormalizadoNulo.Contains("rejeit")
            })
            Return
        End If

        If token.Type = JTokenType.Object Then
            For Each propriedade As JProperty In token.Children(Of JProperty)()
                Dim novoCaminho = If(String.IsNullOrWhiteSpace(caminho), propriedade.Name, caminho & " > " & propriedade.Name)
                AdicionarCamposJson(campos, propriedade.Value, novoCaminho)
            Next
            Return
        End If

        If token.Type = JTokenType.Array Then
            ' A resposta da planilha usa uma lista de registros no formato
            ' { "campo": "...", "resposta": "..." }. Cada par representa
            ' uma pergunta do formulário e sua resposta. Se ele for tratado
            ' como JSON genérico, "campo" e "resposta" acabam aparecendo
            ' separados e os valores não chegam aos campos da identificação.
            If ArrayDeCamposERespostas(token) Then
                For Each item As JToken In token.Children()
                    Dim pergunta = If(item("campo") Is Nothing, String.Empty, item("campo").ToString()).Trim()
                    Dim resposta = If(item("resposta") Is Nothing, String.Empty, item("resposta").ToString()).Trim()
                    Dim chave = NormalizarCampo(pergunta)

                    campos.Add(New CampoExibicao With {
                        .Secao = ClassificarSecao(chave),
                        .Caminho = pergunta,
                        .Rotulo = If(String.IsNullOrWhiteSpace(pergunta), "Campo", pergunta),
                        .Valor = If(String.IsNullOrWhiteSpace(resposta), "Não informado", resposta),
                        .EhRejeito = chave.Contains("rejeit")
                    })
                Next
                Return
            End If

            Dim indice As Integer = 1
            For Each item In token.Children()
                AdicionarCamposJson(campos, item, caminho & " [" & indice.ToString(CultureInfo.InvariantCulture) & "]")
                indice += 1
            Next
            If indice = 1 Then
                Dim caminhoNormalizadoVazio = Normalizar(caminho)
                campos.Add(New CampoExibicao With {
                    .Secao = ClassificarSecao(caminhoNormalizadoVazio),
                    .Caminho = caminho,
                    .Rotulo = RotuloLegivel(caminho),
                    .Valor = "Nenhum",
                    .EhRejeito = caminhoNormalizadoVazio.Contains("rejeit")
                })
            End If
            Return
        End If

        Dim caminhoNormalizado = Normalizar(caminho)
        Dim valorNormalizado = Normalizar(token.ToString())
        campos.Add(New CampoExibicao With {
            .Secao = ClassificarSecao(caminhoNormalizado & " " & valorNormalizado),
            .Caminho = caminho,
            .Rotulo = RotuloLegivel(caminho),
            .Valor = token.ToString(),
            .EhRejeito = (caminhoNormalizado & " " & valorNormalizado).Contains("rejeit")
        })
    End Sub

    Private Shared Function ArrayDeCamposERespostas(token As JToken) As Boolean
        If token Is Nothing OrElse token.Type <> JTokenType.Array OrElse Not token.HasValues Then Return False

        For Each item As JToken In token.Children()
            If item.Type <> JTokenType.Object OrElse item("campo") Is Nothing OrElse item("resposta") Is Nothing Then
                Return False
            End If
        Next

        Return True
    End Function

    Private Shared Function ClassificarSecao(chave As String) As SecaoDados
        If chave.Contains("como a unidade vai solicitar o cadastro") OrElse
           chave.Contains("forma de solicitacao do cadastro") OrElse
           chave.Contains("cpf") OrElse chave.Contains("cnpj") OrElse
           chave.Contains("tipo de estabelecimento") OrElse chave.Contains("razao social") OrElse
           chave.Contains("nome fantasia") OrElse chave.Contains("logradouro") OrElse
           chave.Contains("endereco da unidade") OrElse chave.Contains("numero do endereco") OrElse
           chave = "numero" OrElse chave.Contains("bairro") OrElse chave.Contains("cep") OrElse
           chave.Contains("complemento") OrElse chave.Contains("telefone") OrElse
           chave.Contains("email") OrElse chave.Contains("pessoa de contato") Then Return SecaoDados.Identificacao

        If chave.Contains("licenciamento sanitario") OrElse chave.Contains("alvara") OrElse
           chave.Contains("vigilancia sanitaria") Then Return SecaoDados.VigilanciaSanitaria

        Dim termosEquipamentos() As String = {
            "berco aquecido", "bilirrubinometro", "bomba de infusao", "hemoderivad",
            "balao intra aortico", "caneta de alta rotacao", "caneta de baixa rotacao",
            "compressor odontologico", "amalgamador", "debitometro", "desfibrilador", "eletrocardiografo",
            "eletroencefalografo", "endoscop", "fomo de bier", "forno de bier", "fotopolimerizador",
            "gama camara", "grupo gerador", "gerador", "incubadora", "laparoscopio",
            "marcapasso temporario", "microscopio cirurgico", "monitor de ecg",
            "monitor de pressao", "reanimador pulmonar", "ambu", "respirador",
            "ventilador", "ressonancia magnetica", "usina de oxigenio",
            "controle ambiental", "ar condicionado"
        }
        If termosEquipamentos.Any(Function(termo) chave.Contains(termo)) Then Return SecaoDados.Equipamentos

        Dim termosInstalacoes() As String = {
            "consultorio", "leitos de repouso",
            "leito de repouso", "sala de cirurgia", "salas de cirurgia", "sala de curativo",
            "salas de curativo", "sala de gesso", "salas de gesso", "sala de imunizacao",
            "salas de imunizacao", "sala de nebulizacao", "salas de nebulizacao",
            "sala de pequena cirurgia", "salas de pequena cirurgia", "sala de repouso",
            "salas de repouso", "outros consultorios"
        }
        If termosInstalacoes.Any(Function(termo) chave.Contains(termo)) Then Return SecaoDados.InstalacoesFisicas

        If chave.Contains("rejeit") OrElse chave.Contains("residu") OrElse chave.Contains("equip") OrElse
           chave.Contains("aparelho") OrElse chave.Contains("dispositivo") OrElse chave.Contains("maquina") OrElse
           chave.Contains("ultrassom") OrElse chave.Contains("raio x") OrElse chave.Contains("raiox") OrElse
           chave.Contains("radiolog") OrElse chave.Contains("tomograf") OrElse chave.Contains("mamograf") OrElse
           chave.Contains("autoclave") Then Return SecaoDados.Equipamentos
        If chave.Contains("servic") OrElse chave.Contains("especial") Then Return SecaoDados.ServicosEspecializados
        If chave.Contains("instal") OrElse chave.Contains("fisic") OrElse chave.Contains("predio") Then Return SecaoDados.InstalacoesFisicas
        If chave.Contains("caracter") OrElse chave.Contains("natureza") OrElse chave.Contains("gestao") Then Return SecaoDados.Caracterizacao
        If chave.Contains("atividad") OrElse chave.Contains("funcion") Then Return SecaoDados.Atividades
        If chave.Contains("vigil") OrElse chave.Contains("sanit") Then Return SecaoDados.VigilanciaSanitaria
        ' Campos desconhecidos continuam visíveis, mas não podem poluir a aba
        ' Identificação. Eles ficam em Caracterização até que uma regra própria
        ' seja criada para a pergunta correspondente.
        Return SecaoDados.Caracterizacao
    End Function

    Private Shared Function Normalizar(valor As String) As String
        Dim normalizado = valor.ToLowerInvariant().Normalize(NormalizationForm.FormD)
        Return New String(normalizado.Where(Function(c) CharUnicodeInfo.GetUnicodeCategory(c) <> UnicodeCategory.NonSpacingMark).ToArray())
    End Function

    Private Shared Function NormalizarCampo(valor As String) As String
        Dim comEspacos = Regex.Replace(valor, "([a-z0-9])([A-Z])", "$1 $2")
        Return Regex.Replace(Normalizar(comEspacos), "[^a-z0-9]+", " ").Trim()
    End Function

    Private Shared Function RotuloLegivel(caminho As String) As String
        Dim rotulo = caminho.Split(">"c).Last().Trim()
        rotulo = Regex.Replace(rotulo, "\[\d+\]", "")
        rotulo = Regex.Replace(rotulo, "([a-záéíóúãõç])([A-Z])", "$1 $2")
        rotulo = rotulo.Replace("_", " ").Replace("-", " ").Trim()
        rotulo = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(rotulo.ToLower())
        Return rotulo.Replace("Cpf", "CPF").Replace("Cnpj", "CNPJ").Replace("Cnes", "CNES").Replace("Cbo", "CBO").Replace("Uf", "UF")
    End Function

    Private Sub Filtrar()
        LimparDetalhes(False)
        lista.Rows.Clear()
        historico.Rows.Clear()
        Dim busca = filtros.Text.Trim()
        For Each item In itens
            If item.Protocolo.IndexOf(busca, StringComparison.OrdinalIgnoreCase) < 0 AndAlso item.Unidade.IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) < 0 Then Continue For
            Dim status = StatusDaSolicitacao(item)
            If status.Equals(StatusExcluidoDefinitivamente, StringComparison.OrdinalIgnoreCase) Then Continue For
            historico.Rows(historico.Rows.Add(item.Protocolo, item.Recebido, item.Unidade, item.Contato, item.Telefone, status)).Tag = item
            If status = "PENDENTE" Then
                lista.Rows(lista.Rows.Add(item.Protocolo, item.Recebido, item.Unidade, item.Contato, item.Telefone, status)).Tag = item
            End If
        Next
        lista.ClearSelection()
        historico.ClearSelection()
        aviso.Text = lista.Rows.Count.ToString() & " solicitação(ões). Selecione uma para ver os detalhes."
    End Sub

    Private Function StatusDaSolicitacao(item As CnesSolicitacao) As String
        If item IsNot Nothing AndAlso statusPorProtocolo.ContainsKey(item.Protocolo) AndAlso
           (StatusConhecidos.Contains(statusPorProtocolo(item.Protocolo)) OrElse
            statusPorProtocolo(item.Protocolo).Equals(StatusExcluidoDefinitivamente, StringComparison.OrdinalIgnoreCase)) Then
            Return statusPorProtocolo(item.Protocolo)
        End If
        Return "PENDENTE"
    End Function

    Private Async Sub Buscar(sender As Object, e As EventArgs)
        Await CarregarSolicitacoesAsync()
    End Sub

    Private Async Function CarregarSolicitacoesAsync() As Task
        Await ExecutarAsync(Async Function(ct)
                                itens.Clear()
                                lista.Rows.Clear()
                                LimparDetalhes()
                                aviso.Text = "Buscando as solicitações no Google Sheets…"
                                itens = Await consulta.ListarAsync(ct)
                                statusPorProtocolo = cadastroStatus.Sincronizar(itens)
                                If Not IsDisposed Then Filtrar()
                            End Function)
    End Function

    Private Async Sub Detalhar(sender As Object, e As EventArgs)
        Dim g = TryCast(sender, DataGridView)
        If g Is Nothing OrElse ocupado OrElse g.SelectedRows.Count <> 1 Then Return
        Dim item = DirectCast(g.SelectedRows(0).Tag, CnesSolicitacao)
        Await ExecutarAsync(Async Function(ct)
                                LimparDetalhes()
                                aviso.Text = "Carregando os dados da solicitação…"
                                Dim detalhe = Await consulta.DetalharAsync(item, ct)
                                If IsDisposed Then Return
                                PreencherDados(item, detalhe)
                                aviso.Text = detalhe.Profissionais.Count.ToString() & " vínculo(s) confirmados na planilha."
                            End Function)
    End Sub

    Private Sub ConfigurarGridMovimentos()
        ConfigurarGradeMovimentacoes(dgMovimentos)
    End Sub

    Private Sub ConfigurarGridHistoricoMovimentos()
        ConfigurarGradeMovimentacoes(historicoMovimentos)
    End Sub

    Private Sub ConfigurarGradeMovimentacoes(g As DataGridView)
        Colunas(g, "Protocolo", "CPF", "Nome", "Equipe atual", "Nova equipe", "Data de início")

        Dim status As New DataGridViewComboBoxColumn With {
            .Name = "colStatusMovimento",
            .HeaderText = "Status",
            .MinimumWidth = 110,
            .FlatStyle = FlatStyle.Flat,
            .DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
            .SortMode = DataGridViewColumnSortMode.NotSortable
        }
        status.Items.AddRange(StatusDisponiveis.Cast(Of Object)().ToArray())
        g.Columns.Add(status)

        g.ReadOnly = False
        For Each coluna As DataGridViewColumn In g.Columns
            coluna.ReadOnly = True
        Next
        g.Columns("colStatusMovimento").ReadOnly = False
        g.EditMode = DataGridViewEditMode.EditOnEnter
        g.ScrollBars = ScrollBars.Both
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    End Sub

    Private Sub CarregarCombosMovimentacao()
        Try
            Dim cbos = CnesFirebird.ConsultarCBOS()
            ComboBox1.DataSource = cbos
            ComboBox1.DisplayMember = "DESCRICAO"
            ComboBox1.ValueMember = "COD_CBO"
            ComboBox1.SelectedIndex = -1

            Dim equipes = CnesFirebird.ConsultarTodasEquipes()
            If Not equipes.Columns.Contains("DESCRICAO_EQUIPE") Then
                equipes.Columns.Add("DESCRICAO_EQUIPE", GetType(String))
            End If
            For Each linha As DataRow In equipes.Rows
                Dim nome = Convert.ToString(linha("NOME_EQUIPE")).Trim()
                Dim ine = Convert.ToString(linha("INE")).Trim()
                Dim cnes = Convert.ToString(linha("CNES")).Trim()
                Dim estabelecimento = Convert.ToString(linha("ESTABELECIMENTO")).Trim()
                linha("DESCRICAO_EQUIPE") = nome &
                    If(String.IsNullOrWhiteSpace(ine), "", " - INE: " & ine) &
                    If(String.IsNullOrWhiteSpace(cnes), "", " - CNES: " & cnes) &
                    If(String.IsNullOrWhiteSpace(estabelecimento), "", " - " & estabelecimento)
            Next

            ConfigurarComboEquipes(cbEquipeAtual, equipes.Copy())
            ConfigurarComboEquipes(cbNovaEquipe, equipes)
            CarregarFormasContratoMovimentacao()
        Catch ex As Exception
            aviso.Text = "Não foi possível carregar os combos do CNES: " & ex.Message
        End Try
    End Sub

    Private Shared Sub ConfigurarComboEquipes(combo As ComboBox, dados As DataTable)
        combo.DataSource = dados
        combo.DisplayMember = "DESCRICAO_EQUIPE"
        combo.ValueMember = "INE"
        combo.SelectedIndex = -1
    End Sub

    Private Sub CarregarFormasContratoMovimentacao()
        Dim formas = CnesFirebird.ConsultarFormasContratacaoEstabelecimento()
        cbFormaContratoEstab.DataSource = formas
        cbFormaContratoEstab.DisplayMember = "DESCRICAO"
        cbFormaContratoEstab.ValueMember = "CODIGO"
        cbFormaContratoEstab.SelectedIndex = -1

        cbcbFormaContratoEmpreg.DataSource = Nothing
        cbDetalhamento.DataSource = Nothing
        cbcbFormaContratoEmpreg.SelectedIndex = -1
        cbDetalhamento.SelectedIndex = -1
    End Sub

    Private Sub MovimentoContratoEstabChanged(sender As Object, e As EventArgs)
        Dim codigo = ObterValorComboMovimentacao(cbFormaContratoEstab, String.Empty)
        If String.IsNullOrWhiteSpace(codigo) Then Return

        Try
            Dim formas = CnesFirebird.ConsultarFormasContratacaoEmpregador(codigo)
            cbcbFormaContratoEmpreg.DataSource = formas
            cbcbFormaContratoEmpreg.DisplayMember = "DESCRICAO"
            cbcbFormaContratoEmpreg.ValueMember = "CODIGO"
            cbcbFormaContratoEmpreg.SelectedIndex = -1
            cbDetalhamento.DataSource = Nothing
            cbDetalhamento.SelectedIndex = -1
        Catch ex As Exception
            aviso.Text = "Não foi possível carregar os vínculos do empregador: " & ex.Message
        End Try
    End Sub

    Private Sub MovimentoContratoEmpregChanged(sender As Object, e As EventArgs)
        Dim codigoEstabelecimento = ObterValorComboMovimentacao(cbFormaContratoEstab, String.Empty)
        Dim codigoEmpregador = ObterValorComboMovimentacao(cbcbFormaContratoEmpreg, String.Empty)
        If String.IsNullOrWhiteSpace(codigoEstabelecimento) OrElse
           String.IsNullOrWhiteSpace(codigoEmpregador) Then Return

        Try
            Dim detalhamentos = CnesFirebird.ConsultarDetalhamentosVinculo(codigoEstabelecimento, codigoEmpregador)
            cbDetalhamento.DataSource = detalhamentos
            cbDetalhamento.DisplayMember = "DESCRICAO"
            cbDetalhamento.ValueMember = "CODIGO"
            cbDetalhamento.SelectedIndex = -1
        Catch ex As Exception
            aviso.Text = "Não foi possível carregar os detalhamentos do vínculo: " & ex.Message
        End Try
    End Sub

    Private Async Sub BuscarMovimentacoes(sender As Object, e As EventArgs)
        Await CarregarMovimentacoesAsync()
    End Sub

    Private Async Function CarregarMovimentacoesAsync() As Task
        Await ExecutarAsync(Async Function(ct)
                                aviso.Text = "Buscando movimentações na planilha…"
                                movimentacoes = Await consulta.ListarMovimentacoesAsync(ct)
                                statusPorMovimentacao = cadastroStatus.SincronizarMovimentacoes(movimentacoes)
                                If IsDisposed Then Return
                                PreencherGridMovimentos()
                                PreencherHistoricoMovimentos()
                                LimparCamposMovimentacao()
                                aviso.Text = movimentacoes.Count.ToString(CultureInfo.InvariantCulture) &
                                              " movimentação(ões) encontrada(s). Selecione uma para ver os dados."
                            End Function)
    End Function

    Private Sub PreencherGridMovimentos()
        PreencherGradeMovimentacoes(dgMovimentos, True)
    End Sub

    Private Sub PreencherHistoricoMovimentos()
        PreencherGradeMovimentacoes(historicoMovimentos, False)
    End Sub

    Private Sub PreencherGradeMovimentacoes(g As DataGridView, somentePendentes As Boolean)
        g.Rows.Clear()
        For Each movimento In movimentacoes
            Dim status = StatusDaMovimentacao(movimento)
            If status.Equals(StatusExcluidoDefinitivamente, StringComparison.OrdinalIgnoreCase) Then Continue For
            If somentePendentes AndAlso Not status.Equals("PENDENTE", StringComparison.OrdinalIgnoreCase) Then Continue For

            Dim indice = g.Rows.Add(
                movimento.Protocolo,
                FormatarCpfMovimentacao(movimento.Cpf),
                movimento.Nome,
                movimento.EquipeAtualNome,
                movimento.NovaEquipeNome,
                FormatarDataBr(movimento.DataInicio),
                status)
            g.Rows(indice).Tag = movimento
        Next
        g.ClearSelection()
    End Sub

    Private Function StatusDaMovimentacao(movimento As CnesMovimentacao) As String
        Dim status As String = Nothing
        If movimento IsNot Nothing AndAlso statusPorMovimentacao.TryGetValue(movimento.Chave, status) AndAlso
           (StatusConhecidos.Contains(status) OrElse
            status.Equals(StatusExcluidoDefinitivamente, StringComparison.OrdinalIgnoreCase)) Then
            Return status
        End If
        Return "PENDENTE"
    End Function

    Private Sub MovimentoCellValueChanged(sender As Object, e As DataGridViewCellEventArgs)
        Dim g = TryCast(sender, DataGridView)
        If g Is Nothing OrElse atualizandoStatus OrElse e.RowIndex < 0 OrElse e.ColumnIndex < 0 OrElse
           g.Columns(e.ColumnIndex).Name <> "colStatusMovimento" Then Return

        Dim movimento = TryCast(g.Rows(e.RowIndex).Tag, CnesMovimentacao)
        If movimento Is Nothing Then Return

        Dim novoStatus = Convert.ToString(g.Rows(e.RowIndex).Cells("colStatusMovimento").Value)
        If String.IsNullOrWhiteSpace(novoStatus) Then Return

        Dim statusAnterior = StatusDaMovimentacao(movimento)
        Try
            If novoStatus.Equals("EXCLUIDO", StringComparison.OrdinalIgnoreCase) Then
                Dim confirmacao = MessageBox.Show(
                    "Deseja apagar definitivamente esta movimentação do banco de dados?" &
                    Environment.NewLine & Environment.NewLine &
                    movimento.Nome & Environment.NewLine &
                    "Protocolo: " & movimento.Protocolo &
                    Environment.NewLine & Environment.NewLine &
                    "Esta ação não poderá ser desfeita.",
                    "Excluir movimentação definitivamente",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning)

                If confirmacao <> DialogResult.Yes Then
                    atualizandoStatus = True
                    g.Rows(e.RowIndex).Cells("colStatusMovimento").Value = statusAnterior
                    atualizandoStatus = False
                    Return
                End If

                cadastroStatus.ExcluirMovimentacaoDefinitivamente(movimento.Chave, Environment.UserName)
                statusPorMovimentacao.Remove(movimento.Chave)
                movimentacoes.RemoveAll(Function(item) item IsNot Nothing AndAlso
                    item.Chave.Equals(movimento.Chave, StringComparison.OrdinalIgnoreCase))
                PreencherGridMovimentos()
                PreencherHistoricoMovimentos()
                aviso.Text = "Movimentação excluída definitivamente do banco de dados."
                Return
            End If

            ' Reconcile the selected row before updating it. This also repairs
            ' a stale grid row when the MySQL record was removed externally.
            statusPorMovimentacao = cadastroStatus.SincronizarMovimentacoes(movimentacoes)
            cadastroStatus.AtualizarStatusMovimentacao(movimento.Chave, novoStatus, Environment.UserName)
            statusPorMovimentacao(movimento.Chave) = novoStatus
            PreencherGridMovimentos()
            PreencherHistoricoMovimentos()
        Catch ex As Exception
            atualizandoStatus = True
            g.Rows(e.RowIndex).Cells("colStatusMovimento").Value = statusAnterior
            atualizandoStatus = False
            MessageBox.Show("Não foi possível atualizar o status da movimentação no banco cnes." &
                            Environment.NewLine & Environment.NewLine & ex.Message,
                            "Status da movimentação", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub SalvarMovimento(sender As Object, e As EventArgs)
        If dgMovimentos.SelectedRows.Count <> 1 Then
            MessageBox.Show("Selecione uma movimentação no grid.", "Gravar movimentação",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Dim linhaGrid = dgMovimentos.SelectedRows(0)
        Dim movimento = TryCast(linhaGrid.Tag, CnesMovimentacao)
        If movimento Is Nothing Then Return

        If String.Equals(StatusDaMovimentacao(movimento), "EXCLUIDO", StringComparison.OrdinalIgnoreCase) Then
            MessageBox.Show("Uma movimentação excluída não pode ser gravada. Altere o status para PENDENTE antes de continuar.",
                            "Gravar movimentação", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Dim confirmacao = MessageBox.Show(
            "Gravar movimentação?" & Environment.NewLine & Environment.NewLine &
            movimento.Nome & Environment.NewLine &
            "Equipe nova: " & movimento.NovaEquipeNome,
            "Confirmar movimentação", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
        If confirmacao <> DialogResult.Yes Then Return

        Try
            Dim cpf = SomenteDigitosMovimentacao(mtbCPF.Text)
            If cpf.Length <> 11 Then Throw New ArgumentException("O CPF do profissional é inválido.")

            Dim cnesNovo = ObterCnesEquipeSelecionada(cbNovaEquipe, movimento.NovaEquipeCnes)
            Dim codigoCboNovo = ObterValorComboMovimentacao(ComboBox1, movimento.CboCodigo)
            Dim codigoVinculoNovo = ObterCodigoVinculoMovimentacao()

            If String.IsNullOrWhiteSpace(cnesNovo) Then Throw New ArgumentException("Selecione a nova equipe.")
            If String.IsNullOrWhiteSpace(codigoCboNovo) Then Throw New ArgumentException("Selecione o CBO.")
            If codigoVinculoNovo.Length <> 6 Then Throw New ArgumentException("Selecione todas as opções do vínculo.")

            movimento.Cpf = cpf
            movimento.Nome = tbNome.Text.Trim()
            movimento.DataInicio = DateTimePicker1.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            movimento.CboCodigo = codigoCboNovo
            movimento.CboDescricao = ObterDescricaoComboMovimentacao(ComboBox1)
            movimento.NumeroConselho = tbConselho.Text.Trim()
            movimento.CargaHorariaSemanal = numericAMB.Value
            movimento.FormaContratoEstabelecimentoCodigo = ObterValorComboMovimentacao(cbFormaContratoEstab, String.Empty)
            movimento.FormaContratoEstabelecimentoDescricao = ObterDescricaoComboMovimentacao(cbFormaContratoEstab)
            movimento.FormaContratoEmpregadorCodigo = ObterValorComboMovimentacao(cbcbFormaContratoEmpreg, String.Empty)
            movimento.FormaContratoEmpregadorDescricao = ObterDescricaoComboMovimentacao(cbcbFormaContratoEmpreg)
            movimento.DetalhamentoCodigo = ObterValorComboMovimentacao(cbDetalhamento, String.Empty)
            movimento.DetalhamentoDescricao = ObterDescricaoComboMovimentacao(cbDetalhamento)
            AplicarEquipeSelecionadaMovimentacao(cbEquipeAtual,
                                                 movimento.EquipeAtualNome,
                                                 movimento.EquipeAtualIne,
                                                 movimento.EquipeAtualCnes)
            AplicarEquipeSelecionadaMovimentacao(cbNovaEquipe,
                                                 movimento.NovaEquipeNome,
                                                 movimento.NovaEquipeIne,
                                                 movimento.NovaEquipeCnes)

            cadastroStatus.SalvarMovimentacao(movimento, Environment.UserName)
            statusPorMovimentacao(movimento.Chave) = "CONCLUIDO"
            linhaGrid.Cells("colStatusMovimento").Value = "CONCLUIDO"
            PreencherHistoricoMovimentos()
            aviso.Text = "Movimentação gravada no banco cnes e marcada como concluída."
            MessageBox.Show("Movimentação gravada com sucesso no banco cnes.",
                            "Gravar movimentação", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As Exception
            MessageBox.Show("Não foi possível gravar a movimentação." & Environment.NewLine & Environment.NewLine & ex.Message,
                            "Gravar movimentação", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Shared Function ObterCnesEquipeSelecionada(combo As ComboBox, fallback As String) As String
        Dim linha = TryCast(combo.SelectedItem, DataRowView)
        If linha IsNot Nothing AndAlso linha.Row.Table.Columns.Contains("CNES") Then
            Dim cnes = Convert.ToString(linha("CNES")).Trim()
            If Not String.IsNullOrWhiteSpace(cnes) Then Return cnes
        End If
        Return If(fallback, String.Empty).Trim()
    End Function

    Private Shared Function ObterDescricaoComboMovimentacao(combo As ComboBox) As String
        Dim item = TryCast(combo.SelectedItem, DataRowView)
        If item IsNot Nothing AndAlso item.Row.Table.Columns.Contains("DESCRICAO") Then
            Return Convert.ToString(item("DESCRICAO")).Trim()
        End If
        Return combo.Text.Trim()
    End Function

    Private Shared Sub AplicarEquipeSelecionadaMovimentacao(combo As ComboBox,
                                                              ByRef nome As String,
                                                              ByRef ine As String,
                                                              ByRef cnes As String)
        Dim item = TryCast(combo.SelectedItem, DataRowView)
        If item Is Nothing Then Return

        If item.Row.Table.Columns.Contains("NOME_EQUIPE") Then nome = Convert.ToString(item("NOME_EQUIPE")).Trim()
        If item.Row.Table.Columns.Contains("INE") Then ine = Convert.ToString(item("INE")).Trim()
        If item.Row.Table.Columns.Contains("CNES") Then cnes = Convert.ToString(item("CNES")).Trim()
    End Sub

    Private Shared Function ObterValorComboMovimentacao(combo As ComboBox, fallback As String) As String
        ' Em ComboBox ligado a DataTable, SelectedValue pode permanecer como
        ' DataRowView durante a troca de fonte. O item selecionado é a fonte
        ' confiável para obter o código nesse intervalo.
        Dim item = TryCast(combo.SelectedItem, DataRowView)
        If item IsNot Nothing AndAlso
           item.Row IsNot Nothing AndAlso
           item.Row.Table IsNot Nothing AndAlso
           item.Row.Table.Columns.Contains(combo.ValueMember) Then
            Dim valorItem = Convert.ToString(item(combo.ValueMember)).Trim()
            If Not String.IsNullOrWhiteSpace(valorItem) Then Return valorItem
        End If

        If combo.SelectedValue IsNot Nothing AndAlso
           Not TypeOf combo.SelectedValue Is DataRowView Then
            Dim valorSelecionado = Convert.ToString(combo.SelectedValue).Trim()
            If Not String.IsNullOrWhiteSpace(valorSelecionado) AndAlso
               Not valorSelecionado.Equals("System.Data.DataRowView", StringComparison.OrdinalIgnoreCase) Then
                Return valorSelecionado
            End If
        End If
        Return If(fallback, String.Empty).Trim()
    End Function

    Private Function ObterCodigoVinculoMovimentacao() As String
        Dim estabelecimento = ObterValorComboMovimentacao(cbFormaContratoEstab, String.Empty)
        Dim empregador = ObterValorComboMovimentacao(cbcbFormaContratoEmpreg, String.Empty)
        Dim detalhamento = ObterValorComboMovimentacao(cbDetalhamento, String.Empty)

        Dim detalhamentoNumerico = New String(If(detalhamento, String.Empty).TakeWhile(AddressOf Char.IsDigit).ToArray())
        If detalhamentoNumerico.Length = 6 Then Return detalhamentoNumerico

        Dim partes As New List(Of String)
        For Each valor In New String() {estabelecimento, empregador, detalhamento}
            Dim codigo = New String(If(valor, String.Empty).TakeWhile(AddressOf Char.IsDigit).ToArray())
            If codigo.Length = 0 Then Return String.Empty
            partes.Add(codigo.PadLeft(2, "0"c))
        Next
        Return String.Join(String.Empty, partes)
    End Function

    Private Shared Function SomenteDigitosMovimentacao(valor As String) As String
        Return New String(If(valor, String.Empty).Where(AddressOf Char.IsDigit).ToArray())
    End Function

    Private Sub MovimentoCellClick(sender As Object, e As DataGridViewCellEventArgs)
        Dim g = TryCast(sender, DataGridView)
        If g Is Nothing OrElse e.RowIndex < 0 OrElse e.RowIndex >= g.Rows.Count Then Return
        If e.ColumnIndex >= 0 AndAlso g.Columns(e.ColumnIndex).Name = "colStatusMovimento" Then Return
        Dim movimento = TryCast(g.Rows(e.RowIndex).Tag, CnesMovimentacao)
        If movimento Is Nothing Then Return
        PreencherCamposMovimentacao(movimento)
    End Sub

    Private Sub PreencherCamposMovimentacao(movimento As CnesMovimentacao)
        mtbCPF.Text = FormatarCpfMovimentacao(movimento.Cpf)
        tbNome.Text = movimento.Nome
        tbConselho.Text = If(movimento.NumeroConselho, String.Empty).Trim()

        Dim dataInicio As DateTime
        If DateTime.TryParse(movimento.DataInicio, CultureInfo.InvariantCulture,
                             DateTimeStyles.AllowWhiteSpaces, dataInicio) Then
            DateTimePicker1.Value = dataInicio.Date
        End If

        SelecionarComboOuTexto(cbEquipeAtual, movimento.EquipeAtualIne,
                               MontarEquipeMovimentacao(movimento.EquipeAtualNome,
                                                        movimento.EquipeAtualIne,
                                                        movimento.EquipeAtualCnes))
        SelecionarComboOuTexto(cbNovaEquipe, movimento.NovaEquipeIne,
                               MontarEquipeMovimentacao(movimento.NovaEquipeNome,
                                                        movimento.NovaEquipeIne,
                                                        movimento.NovaEquipeCnes))
        SelecionarComboOuTexto(ComboBox1, movimento.CboCodigo,
                               movimento.CboCodigo & If(String.IsNullOrWhiteSpace(movimento.CboDescricao),
                                                         "", " - " & movimento.CboDescricao))

        SelecionarComboOuTexto(cbFormaContratoEstab, movimento.FormaContratoEstabelecimentoCodigo,
                               MontarCodigoDescricao(movimento.FormaContratoEstabelecimentoCodigo,
                                                     movimento.FormaContratoEstabelecimentoDescricao))
        MovimentoContratoEstabChanged(Nothing, EventArgs.Empty)
        SelecionarComboOuTexto(cbcbFormaContratoEmpreg, movimento.FormaContratoEmpregadorCodigo,
                               MontarCodigoDescricao(movimento.FormaContratoEmpregadorCodigo,
                                                     movimento.FormaContratoEmpregadorDescricao))
        MovimentoContratoEmpregChanged(Nothing, EventArgs.Empty)
        SelecionarComboOuTexto(cbDetalhamento, movimento.DetalhamentoCodigo,
                               MontarCodigoDescricao(movimento.DetalhamentoCodigo,
                                                     movimento.DetalhamentoDescricao))

        numericAMB.Value = LimitarValorNumerico(movimento.CargaHorariaSemanal, numericAMB)
        NumericHosp.Value = 0D
        NumericOutros.Value = 0D
    End Sub

    Private Sub LimparCamposMovimentacao()
        mtbCPF.Clear()
        tbNome.Clear()
        tbConselho.Clear()
        DateTimePicker1.Value = DateTime.Today
        LimparComboMovimentacao(cbEquipeAtual)
        LimparComboMovimentacao(cbNovaEquipe)
        LimparComboMovimentacao(ComboBox1)
        LimparComboMovimentacao(cbFormaContratoEstab)
        LimparComboMovimentacao(cbcbFormaContratoEmpreg)
        LimparComboMovimentacao(cbDetalhamento)
        numericAMB.Value = 0D
        NumericHosp.Value = 0D
        NumericOutros.Value = 0D
    End Sub

    Private Shared Sub ExibirValorCombo(combo As ComboBox, valor As String)
        If String.IsNullOrWhiteSpace(valor) Then
            LimparComboMovimentacao(combo)
            Return
        End If

        If combo.DataSource IsNot Nothing Then
            combo.SelectedIndex = -1
            combo.Text = valor
            Return
        End If

        combo.Items.Clear()
        combo.DataSource = Nothing
        If String.IsNullOrWhiteSpace(valor) Then
            combo.Text = String.Empty
            Return
        End If

        combo.Items.Add(valor)
        combo.SelectedIndex = 0
    End Sub

    Private Shared Sub LimparComboMovimentacao(combo As ComboBox)
        If combo.DataSource IsNot Nothing Then
            combo.SelectedIndex = -1
            combo.Text = String.Empty
        Else
            combo.Items.Clear()
            combo.Text = String.Empty
        End If
    End Sub

    Private Shared Sub SelecionarComboOuTexto(combo As ComboBox, valor As String, textoFallback As String)
        If combo.DataSource Is Nothing Then
            ExibirValorCombo(combo, textoFallback)
            Return
        End If

        If String.IsNullOrWhiteSpace(valor) Then
            LimparComboMovimentacao(combo)
            Return
        End If

        If Not SelecionarComboPorCodigo(combo, valor) AndAlso
           Not SelecionarComboPorDescricao(combo, textoFallback) Then
            combo.Text = textoFallback
        End If
    End Sub

    Private Shared Function SelecionarComboPorCodigo(combo As ComboBox, codigo As String) As Boolean
        Dim codigoInformado = If(codigo, String.Empty).Trim()
        If String.IsNullOrWhiteSpace(codigoInformado) Then Return False

        For indice As Integer = 0 To combo.Items.Count - 1
            Dim item = TryCast(combo.Items(indice), DataRowView)
            If item Is Nothing OrElse item.Row Is Nothing OrElse item.Row.Table Is Nothing Then Continue For
            If Not item.Row.Table.Columns.Contains(combo.ValueMember) Then Continue For

            Dim codigoItem = Convert.ToString(item(combo.ValueMember)).Trim()
            If codigoItem.Equals(codigoInformado, StringComparison.OrdinalIgnoreCase) OrElse
               codigoItem.PadLeft(2, "0"c).Equals(codigoInformado.PadLeft(2, "0"c), StringComparison.OrdinalIgnoreCase) Then
                combo.SelectedIndex = indice
                Return combo.SelectedIndex = indice
            End If
        Next

        combo.SelectedIndex = -1
        Return False
    End Function

    Private Shared Function SelecionarComboPorDescricao(combo As ComboBox, texto As String) As Boolean
        Dim descricaoInformada = If(texto, String.Empty).Trim()
        If String.IsNullOrWhiteSpace(descricaoInformada) Then Return False

        ' Os dados da movimentação podem trazer o subcódigo (por exemplo, 01),
        ' enquanto o CNES expõe o código completo (por exemplo, 010101). Nessa
        ' situação, a descrição identifica o mesmo item sem deixar o combo
        ' apenas com texto digitado e SelectedIndex = -1.
        Dim separador = descricaoInformada.IndexOf(" - ", StringComparison.Ordinal)
        If separador >= 0 Then descricaoInformada = descricaoInformada.Substring(separador + 3).Trim()

        For indice As Integer = 0 To combo.Items.Count - 1
            Dim item = TryCast(combo.Items(indice), DataRowView)
            If item Is Nothing OrElse item.Row Is Nothing OrElse item.Row.Table Is Nothing Then Continue For
            If Not item.Row.Table.Columns.Contains(combo.DisplayMember) Then Continue For

            Dim descricaoItem = Convert.ToString(item(combo.DisplayMember)).Trim()
            If descricaoItem.Equals(descricaoInformada, StringComparison.OrdinalIgnoreCase) Then
                combo.SelectedIndex = indice
                Return combo.SelectedIndex = indice
            End If
        Next

        Return False
    End Function

    Private Shared Function MontarEquipeMovimentacao(nome As String, ine As String, cnes As String) As String
        Dim valor = If(nome, String.Empty).Trim()
        If Not String.IsNullOrWhiteSpace(ine) Then valor &= " - INE: " & ine.Trim()
        If Not String.IsNullOrWhiteSpace(cnes) Then valor &= " - CNES: " & cnes.Trim()
        Return valor.Trim(" "c, "-"c)
    End Function

    Private Shared Function MontarCodigoDescricao(codigo As String, descricao As String) As String
        If String.IsNullOrWhiteSpace(codigo) Then Return If(descricao, String.Empty).Trim()
        If String.IsNullOrWhiteSpace(descricao) Then Return codigo.Trim()
        Return codigo.Trim() & " - " & descricao.Trim()
    End Function

    Private Shared Function LimitarValorNumerico(valor As Decimal, controle As NumericUpDown) As Decimal
        Return Math.Max(controle.Minimum, Math.Min(controle.Maximum, valor))
    End Function

    Private Shared Function FormatarCpfMovimentacao(valor As String) As String
        Dim digitos = New String(If(valor, String.Empty).Where(AddressOf Char.IsDigit).ToArray())
        If digitos.Length <> 11 Then Return If(valor, String.Empty).Trim()
        Return digitos.Substring(0, 3) & "." & digitos.Substring(3, 3) & "." &
               digitos.Substring(6, 3) & "-" & digitos.Substring(9, 2)
    End Function

    Private Async Function ExecutarAsync(acao As Func(Of CancellationToken, Task)) As Task
        If ocupado Then Return
        ocupado = True
        atualizar.Enabled = False
        filtros.Enabled = False
        lista.Enabled = False
        UseWaitCursor = True
        Try
            Using limite = CancellationTokenSource.CreateLinkedTokenSource(tempoVida.Token)
                limite.CancelAfter(TimeSpan.FromMinutes(3))
                Await acao(limite.Token)
            End Using
        Catch ex As OperationCanceledException
            If Not IsDisposed Then aviso.Text = "Consulta interrompida ou tempo esgotado. Tente novamente."
        Catch ex As TokenResponseException
            If Not IsDisposed Then aviso.Text = "O Google não autorizou a consulta. Confira a configuração OAuth e a conta selecionada."
        Catch ex As HttpRequestException
            If Not IsDisposed Then aviso.Text = "Falha na comunicação com o Google Sheets. Confira a conexão e tente novamente."
        Catch ex As InvalidOperationException
            If Not IsDisposed Then aviso.Text = ex.Message
        Catch ex As Exception
            If Not IsDisposed Then aviso.Text = "Não foi possível consultar os dados. Confira a configuração e tente novamente."
        Finally
            ocupado = False
            If Not IsDisposed Then
                atualizar.Enabled = True
                filtros.Enabled = True
                lista.Enabled = True
                UseWaitCursor = False
            End If
        End Try
    End Function

    Private Sub InitializeComponent()
        Dim DataGridViewCellStyle1 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle2 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle3 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle4 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle5 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle6 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle7 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle8 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle9 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle10 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle11 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle12 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle13 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle14 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim DataGridViewCellStyle15 As System.Windows.Forms.DataGridViewCellStyle = New System.Windows.Forms.DataGridViewCellStyle()
        Dim resources As System.ComponentModel.ComponentResourceManager = New System.ComponentModel.ComponentResourceManager(GetType(FormCNESConsultaOnline))
        Me.atualizar = New System.Windows.Forms.Button()
        Me.filtros = New System.Windows.Forms.TextBox()
        Me.Label1 = New System.Windows.Forms.Label()
        Me.lista = New System.Windows.Forms.DataGridView()
        Me.TabControl1 = New System.Windows.Forms.TabControl()
        Me.TabPageIdentificacao = New System.Windows.Forms.TabPage()
        Me.respostas = New System.Windows.Forms.TextBox()
        Me.TabPageVigSanitaria = New System.Windows.Forms.TabPage()
        Me.TabPageAtividades = New System.Windows.Forms.TabPage()
        Me.TabPageCaracterizacao = New System.Windows.Forms.TabPage()
        Me.TabPageInstFisicas = New System.Windows.Forms.TabPage()
        Me.TabPageServEspec = New System.Windows.Forms.TabPage()
        Me.TabPageEquipamentos = New System.Windows.Forms.TabPage()
        Me.TabPageProfissionais = New System.Windows.Forms.TabPage()
        Me.profissionais = New System.Windows.Forms.DataGridView()
        Me.TabPageHistorico = New System.Windows.Forms.TabPage()
        Me.historico = New System.Windows.Forms.DataGridView()
        Me.aviso = New System.Windows.Forms.Label()
        Me.TabControl2 = New System.Windows.Forms.TabControl()
        Me.TabPage1 = New System.Windows.Forms.TabPage()
        Me.TabPage2 = New System.Windows.Forms.TabPage()
        Me.TabControl3 = New System.Windows.Forms.TabControl()
        Me.TabPage3 = New System.Windows.Forms.TabPage()
        Me.btSalvarMovimento = New System.Windows.Forms.Button()
        Me.GroupBox3 = New System.Windows.Forms.GroupBox()
        Me.tbConselho = New System.Windows.Forms.TextBox()
        Me.Label12 = New System.Windows.Forms.Label()
        Me.Label9 = New System.Windows.Forms.Label()
        Me.NumericOutros = New System.Windows.Forms.NumericUpDown()
        Me.ComboBox1 = New System.Windows.Forms.ComboBox()
        Me.Label10 = New System.Windows.Forms.Label()
        Me.Label8 = New System.Windows.Forms.Label()
        Me.NumericHosp = New System.Windows.Forms.NumericUpDown()
        Me.cbFormaContratoEstab = New System.Windows.Forms.ComboBox()
        Me.Label11 = New System.Windows.Forms.Label()
        Me.numericAMB = New System.Windows.Forms.NumericUpDown()
        Me.Label252 = New System.Windows.Forms.Label()
        Me.Label6 = New System.Windows.Forms.Label()
        Me.cbcbFormaContratoEmpreg = New System.Windows.Forms.ComboBox()
        Me.cbDetalhamento = New System.Windows.Forms.ComboBox()
        Me.Label7 = New System.Windows.Forms.Label()
        Me.GroupBox2 = New System.Windows.Forms.GroupBox()
        Me.Label5 = New System.Windows.Forms.Label()
        Me.cbNovaEquipe = New System.Windows.Forms.ComboBox()
        Me.Label4 = New System.Windows.Forms.Label()
        Me.cbEquipeAtual = New System.Windows.Forms.ComboBox()
        Me.DateTimePicker1 = New System.Windows.Forms.DateTimePicker()
        Me.Label3 = New System.Windows.Forms.Label()
        Me.GroupBox1 = New System.Windows.Forms.GroupBox()
        Me.tbNome = New System.Windows.Forms.TextBox()
        Me.Label2 = New System.Windows.Forms.Label()
        Me.mtbCPF = New System.Windows.Forms.MaskedTextBox()
        Me.tbCPF = New System.Windows.Forms.Label()
        Me.TabPage4 = New System.Windows.Forms.TabPage()
        Me.historicoMovimentos = New System.Windows.Forms.DataGridView()
        Me.btBuscarMovimento = New System.Windows.Forms.Button()
        Me.dgMovimentos = New System.Windows.Forms.DataGridView()
        CType(Me.lista, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.TabControl1.SuspendLayout()
        Me.TabPageIdentificacao.SuspendLayout()
        Me.TabPageProfissionais.SuspendLayout()
        CType(Me.profissionais, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.TabPageHistorico.SuspendLayout()
        CType(Me.historico, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.TabControl2.SuspendLayout()
        Me.TabPage1.SuspendLayout()
        Me.TabPage2.SuspendLayout()
        Me.TabControl3.SuspendLayout()
        Me.TabPage3.SuspendLayout()
        Me.GroupBox3.SuspendLayout()
        CType(Me.NumericOutros, System.ComponentModel.ISupportInitialize).BeginInit()
        CType(Me.NumericHosp, System.ComponentModel.ISupportInitialize).BeginInit()
        CType(Me.numericAMB, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.GroupBox2.SuspendLayout()
        Me.GroupBox1.SuspendLayout()
        Me.TabPage4.SuspendLayout()
        CType(Me.historicoMovimentos, System.ComponentModel.ISupportInitialize).BeginInit()
        CType(Me.dgMovimentos, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.SuspendLayout()
        '
        'atualizar
        '
        Me.atualizar.Location = New System.Drawing.Point(7, 6)
        Me.atualizar.Name = "atualizar"
        Me.atualizar.Size = New System.Drawing.Size(116, 23)
        Me.atualizar.TabIndex = 0
        Me.atualizar.Text = "Buscar solicitações"
        Me.atualizar.UseVisualStyleBackColor = True
        '
        'filtros
        '
        Me.filtros.Location = New System.Drawing.Point(185, 8)
        Me.filtros.Name = "filtros"
        Me.filtros.Size = New System.Drawing.Size(217, 20)
        Me.filtros.TabIndex = 2
        '
        'Label1
        '
        Me.Label1.AutoSize = True
        Me.Label1.Location = New System.Drawing.Point(129, 11)
        Me.Label1.Name = "Label1"
        Me.Label1.Size = New System.Drawing.Size(55, 13)
        Me.Label1.TabIndex = 3
        Me.Label1.Text = "Protocolo:"
        '
        'lista
        '
        Me.lista.AllowUserToAddRows = False
        Me.lista.AllowUserToDeleteRows = False
        Me.lista.AllowUserToOrderColumns = True
        Me.lista.AllowUserToResizeRows = False
        Me.lista.Anchor = System.Windows.Forms.AnchorStyles.None
        Me.lista.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill
        Me.lista.BackgroundColor = System.Drawing.Color.FromArgb(CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer))
        Me.lista.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.lista.ClipboardCopyMode = System.Windows.Forms.DataGridViewClipboardCopyMode.EnableWithoutHeaderText
        DataGridViewCellStyle1.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle1.BackColor = System.Drawing.SystemColors.Control
        DataGridViewCellStyle1.Font = New System.Drawing.Font("Microsoft Sans Serif", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        DataGridViewCellStyle1.ForeColor = System.Drawing.SystemColors.WindowText
        DataGridViewCellStyle1.SelectionBackColor = System.Drawing.SystemColors.Highlight
        DataGridViewCellStyle1.SelectionForeColor = System.Drawing.SystemColors.HighlightText
        DataGridViewCellStyle1.WrapMode = System.Windows.Forms.DataGridViewTriState.[True]
        Me.lista.ColumnHeadersDefaultCellStyle = DataGridViewCellStyle1
        Me.lista.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize
        Me.lista.Cursor = System.Windows.Forms.Cursors.Arrow
        DataGridViewCellStyle2.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle2.BackColor = System.Drawing.Color.FromArgb(CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer))
        DataGridViewCellStyle2.Font = New System.Drawing.Font("Calibri", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        DataGridViewCellStyle2.ForeColor = System.Drawing.Color.White
        DataGridViewCellStyle2.SelectionBackColor = System.Drawing.Color.OrangeRed
        DataGridViewCellStyle2.SelectionForeColor = System.Drawing.SystemColors.Window
        DataGridViewCellStyle2.WrapMode = System.Windows.Forms.DataGridViewTriState.[False]
        Me.lista.DefaultCellStyle = DataGridViewCellStyle2
        Me.lista.EditMode = System.Windows.Forms.DataGridViewEditMode.EditOnF2
        Me.lista.Location = New System.Drawing.Point(7, 35)
        Me.lista.MultiSelect = False
        Me.lista.Name = "lista"
        Me.lista.ReadOnly = True
        Me.lista.RowHeadersBorderStyle = System.Windows.Forms.DataGridViewHeaderBorderStyle.Sunken
        DataGridViewCellStyle3.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle3.BackColor = System.Drawing.SystemColors.Control
        DataGridViewCellStyle3.Font = New System.Drawing.Font("Microsoft Sans Serif", 8.25!)
        DataGridViewCellStyle3.ForeColor = System.Drawing.SystemColors.WindowText
        DataGridViewCellStyle3.SelectionBackColor = System.Drawing.SystemColors.ControlDark
        DataGridViewCellStyle3.SelectionForeColor = System.Drawing.SystemColors.HighlightText
        DataGridViewCellStyle3.WrapMode = System.Windows.Forms.DataGridViewTriState.[True]
        Me.lista.RowHeadersDefaultCellStyle = DataGridViewCellStyle3
        Me.lista.RowHeadersWidth = 4
        Me.lista.RowHeadersWidthSizeMode = System.Windows.Forms.DataGridViewRowHeadersWidthSizeMode.DisableResizing
        Me.lista.ScrollBars = System.Windows.Forms.ScrollBars.Vertical
        Me.lista.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect
        Me.lista.Size = New System.Drawing.Size(751, 187)
        Me.lista.TabIndex = 56
        Me.lista.TabStop = False
        '
        'TabControl1
        '
        Me.TabControl1.Controls.Add(Me.TabPageIdentificacao)
        Me.TabControl1.Controls.Add(Me.TabPageVigSanitaria)
        Me.TabControl1.Controls.Add(Me.TabPageAtividades)
        Me.TabControl1.Controls.Add(Me.TabPageCaracterizacao)
        Me.TabControl1.Controls.Add(Me.TabPageInstFisicas)
        Me.TabControl1.Controls.Add(Me.TabPageServEspec)
        Me.TabControl1.Controls.Add(Me.TabPageEquipamentos)
        Me.TabControl1.Controls.Add(Me.TabPageProfissionais)
        Me.TabControl1.Controls.Add(Me.TabPageHistorico)
        Me.TabControl1.Location = New System.Drawing.Point(3, 228)
        Me.TabControl1.Name = "TabControl1"
        Me.TabControl1.SelectedIndex = 0
        Me.TabControl1.Size = New System.Drawing.Size(759, 305)
        Me.TabControl1.TabIndex = 57
        '
        'TabPageIdentificacao
        '
        Me.TabPageIdentificacao.BackColor = System.Drawing.Color.White
        Me.TabPageIdentificacao.Controls.Add(Me.respostas)
        Me.TabPageIdentificacao.Location = New System.Drawing.Point(4, 22)
        Me.TabPageIdentificacao.Name = "TabPageIdentificacao"
        Me.TabPageIdentificacao.Padding = New System.Windows.Forms.Padding(3)
        Me.TabPageIdentificacao.Size = New System.Drawing.Size(751, 279)
        Me.TabPageIdentificacao.TabIndex = 0
        Me.TabPageIdentificacao.Text = "Identificação"
        '
        'respostas
        '
        Me.respostas.Dock = System.Windows.Forms.DockStyle.Fill
        Me.respostas.Location = New System.Drawing.Point(3, 3)
        Me.respostas.Multiline = True
        Me.respostas.Name = "respostas"
        Me.respostas.ScrollBars = System.Windows.Forms.ScrollBars.Vertical
        Me.respostas.Size = New System.Drawing.Size(745, 273)
        Me.respostas.TabIndex = 0
        '
        'TabPageVigSanitaria
        '
        Me.TabPageVigSanitaria.Location = New System.Drawing.Point(4, 22)
        Me.TabPageVigSanitaria.Name = "TabPageVigSanitaria"
        Me.TabPageVigSanitaria.Size = New System.Drawing.Size(751, 279)
        Me.TabPageVigSanitaria.TabIndex = 2
        Me.TabPageVigSanitaria.Text = "Vigilância sanitária"
        Me.TabPageVigSanitaria.UseVisualStyleBackColor = True
        '
        'TabPageAtividades
        '
        Me.TabPageAtividades.Location = New System.Drawing.Point(4, 22)
        Me.TabPageAtividades.Name = "TabPageAtividades"
        Me.TabPageAtividades.Size = New System.Drawing.Size(751, 279)
        Me.TabPageAtividades.TabIndex = 3
        Me.TabPageAtividades.Text = "Atividades"
        Me.TabPageAtividades.UseVisualStyleBackColor = True
        '
        'TabPageCaracterizacao
        '
        Me.TabPageCaracterizacao.Location = New System.Drawing.Point(4, 22)
        Me.TabPageCaracterizacao.Name = "TabPageCaracterizacao"
        Me.TabPageCaracterizacao.Size = New System.Drawing.Size(751, 279)
        Me.TabPageCaracterizacao.TabIndex = 4
        Me.TabPageCaracterizacao.Text = "Caracterização"
        Me.TabPageCaracterizacao.UseVisualStyleBackColor = True
        '
        'TabPageInstFisicas
        '
        Me.TabPageInstFisicas.Location = New System.Drawing.Point(4, 22)
        Me.TabPageInstFisicas.Name = "TabPageInstFisicas"
        Me.TabPageInstFisicas.Size = New System.Drawing.Size(751, 279)
        Me.TabPageInstFisicas.TabIndex = 5
        Me.TabPageInstFisicas.Text = "Instalações físicas"
        Me.TabPageInstFisicas.UseVisualStyleBackColor = True
        '
        'TabPageServEspec
        '
        Me.TabPageServEspec.Location = New System.Drawing.Point(4, 22)
        Me.TabPageServEspec.Name = "TabPageServEspec"
        Me.TabPageServEspec.Size = New System.Drawing.Size(751, 279)
        Me.TabPageServEspec.TabIndex = 6
        Me.TabPageServEspec.Text = "Serviços especializados"
        Me.TabPageServEspec.UseVisualStyleBackColor = True
        '
        'TabPageEquipamentos
        '
        Me.TabPageEquipamentos.Location = New System.Drawing.Point(4, 22)
        Me.TabPageEquipamentos.Name = "TabPageEquipamentos"
        Me.TabPageEquipamentos.Size = New System.Drawing.Size(751, 279)
        Me.TabPageEquipamentos.TabIndex = 7
        Me.TabPageEquipamentos.Text = "Equipamentos"
        Me.TabPageEquipamentos.UseVisualStyleBackColor = True
        '
        'TabPageProfissionais
        '
        Me.TabPageProfissionais.BackColor = System.Drawing.Color.White
        Me.TabPageProfissionais.Controls.Add(Me.profissionais)
        Me.TabPageProfissionais.Location = New System.Drawing.Point(4, 22)
        Me.TabPageProfissionais.Name = "TabPageProfissionais"
        Me.TabPageProfissionais.Padding = New System.Windows.Forms.Padding(3)
        Me.TabPageProfissionais.Size = New System.Drawing.Size(751, 279)
        Me.TabPageProfissionais.TabIndex = 1
        Me.TabPageProfissionais.Text = "Profissionais"
        '
        'profissionais
        '
        Me.profissionais.AllowUserToAddRows = False
        Me.profissionais.AllowUserToDeleteRows = False
        Me.profissionais.AllowUserToOrderColumns = True
        Me.profissionais.AllowUserToResizeRows = False
        Me.profissionais.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Bottom) _
            Or System.Windows.Forms.AnchorStyles.Left), System.Windows.Forms.AnchorStyles)
        Me.profissionais.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.DisplayedCells
        Me.profissionais.BackgroundColor = System.Drawing.Color.FromArgb(CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer))
        Me.profissionais.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.profissionais.ClipboardCopyMode = System.Windows.Forms.DataGridViewClipboardCopyMode.EnableWithoutHeaderText
        DataGridViewCellStyle4.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle4.BackColor = System.Drawing.SystemColors.Control
        DataGridViewCellStyle4.Font = New System.Drawing.Font("Microsoft Sans Serif", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        DataGridViewCellStyle4.ForeColor = System.Drawing.SystemColors.WindowText
        DataGridViewCellStyle4.SelectionBackColor = System.Drawing.SystemColors.Highlight
        DataGridViewCellStyle4.SelectionForeColor = System.Drawing.SystemColors.HighlightText
        DataGridViewCellStyle4.WrapMode = System.Windows.Forms.DataGridViewTriState.[True]
        Me.profissionais.ColumnHeadersDefaultCellStyle = DataGridViewCellStyle4
        Me.profissionais.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize
        Me.profissionais.Cursor = System.Windows.Forms.Cursors.Arrow
        DataGridViewCellStyle5.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle5.BackColor = System.Drawing.Color.FromArgb(CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer))
        DataGridViewCellStyle5.Font = New System.Drawing.Font("Calibri", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        DataGridViewCellStyle5.ForeColor = System.Drawing.Color.White
        DataGridViewCellStyle5.SelectionBackColor = System.Drawing.Color.OrangeRed
        DataGridViewCellStyle5.SelectionForeColor = System.Drawing.SystemColors.Window
        DataGridViewCellStyle5.WrapMode = System.Windows.Forms.DataGridViewTriState.[False]
        Me.profissionais.DefaultCellStyle = DataGridViewCellStyle5
        Me.profissionais.EditMode = System.Windows.Forms.DataGridViewEditMode.EditOnF2
        Me.profissionais.Location = New System.Drawing.Point(0, 2)
        Me.profissionais.MultiSelect = False
        Me.profissionais.Name = "profissionais"
        Me.profissionais.RowHeadersBorderStyle = System.Windows.Forms.DataGridViewHeaderBorderStyle.Sunken
        DataGridViewCellStyle6.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle6.BackColor = System.Drawing.SystemColors.Control
        DataGridViewCellStyle6.Font = New System.Drawing.Font("Microsoft Sans Serif", 8.25!)
        DataGridViewCellStyle6.ForeColor = System.Drawing.SystemColors.WindowText
        DataGridViewCellStyle6.SelectionBackColor = System.Drawing.SystemColors.ControlDark
        DataGridViewCellStyle6.SelectionForeColor = System.Drawing.SystemColors.HighlightText
        DataGridViewCellStyle6.WrapMode = System.Windows.Forms.DataGridViewTriState.[True]
        Me.profissionais.RowHeadersDefaultCellStyle = DataGridViewCellStyle6
        Me.profissionais.RowHeadersWidth = 4
        Me.profissionais.RowHeadersWidthSizeMode = System.Windows.Forms.DataGridViewRowHeadersWidthSizeMode.DisableResizing
        Me.profissionais.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect
        Me.profissionais.Size = New System.Drawing.Size(751, 277)
        Me.profissionais.TabIndex = 57
        Me.profissionais.TabStop = False
        '
        'TabPageHistorico
        '
        Me.TabPageHistorico.Controls.Add(Me.historico)
        Me.TabPageHistorico.Location = New System.Drawing.Point(4, 22)
        Me.TabPageHistorico.Name = "TabPageHistorico"
        Me.TabPageHistorico.Size = New System.Drawing.Size(751, 279)
        Me.TabPageHistorico.TabIndex = 8
        Me.TabPageHistorico.Text = "Histórico"
        Me.TabPageHistorico.UseVisualStyleBackColor = True
        '
        'historico
        '
        Me.historico.AllowUserToAddRows = False
        Me.historico.AllowUserToDeleteRows = False
        Me.historico.AllowUserToOrderColumns = True
        Me.historico.AllowUserToResizeRows = False
        Me.historico.Anchor = System.Windows.Forms.AnchorStyles.Top
        Me.historico.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill
        Me.historico.BackgroundColor = System.Drawing.Color.FromArgb(CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer))
        Me.historico.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.historico.ClipboardCopyMode = System.Windows.Forms.DataGridViewClipboardCopyMode.EnableWithoutHeaderText
        DataGridViewCellStyle7.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle7.BackColor = System.Drawing.SystemColors.Control
        DataGridViewCellStyle7.Font = New System.Drawing.Font("Microsoft Sans Serif", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        DataGridViewCellStyle7.ForeColor = System.Drawing.SystemColors.WindowText
        DataGridViewCellStyle7.SelectionBackColor = System.Drawing.SystemColors.Highlight
        DataGridViewCellStyle7.SelectionForeColor = System.Drawing.SystemColors.HighlightText
        DataGridViewCellStyle7.WrapMode = System.Windows.Forms.DataGridViewTriState.[True]
        Me.historico.ColumnHeadersDefaultCellStyle = DataGridViewCellStyle7
        Me.historico.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize
        Me.historico.Cursor = System.Windows.Forms.Cursors.Hand
        DataGridViewCellStyle8.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle8.BackColor = System.Drawing.Color.FromArgb(CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer))
        DataGridViewCellStyle8.Font = New System.Drawing.Font("Calibri", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        DataGridViewCellStyle8.ForeColor = System.Drawing.Color.White
        DataGridViewCellStyle8.SelectionBackColor = System.Drawing.Color.OrangeRed
        DataGridViewCellStyle8.SelectionForeColor = System.Drawing.SystemColors.Window
        DataGridViewCellStyle8.WrapMode = System.Windows.Forms.DataGridViewTriState.[False]
        Me.historico.DefaultCellStyle = DataGridViewCellStyle8
        Me.historico.EditMode = System.Windows.Forms.DataGridViewEditMode.EditOnF2
        Me.historico.Location = New System.Drawing.Point(0, 0)
        Me.historico.MultiSelect = False
        Me.historico.Name = "historico"
        Me.historico.ReadOnly = True
        Me.historico.RowHeadersBorderStyle = System.Windows.Forms.DataGridViewHeaderBorderStyle.Sunken
        DataGridViewCellStyle9.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle9.BackColor = System.Drawing.SystemColors.Control
        DataGridViewCellStyle9.Font = New System.Drawing.Font("Microsoft Sans Serif", 8.25!)
        DataGridViewCellStyle9.ForeColor = System.Drawing.SystemColors.WindowText
        DataGridViewCellStyle9.SelectionBackColor = System.Drawing.SystemColors.ControlDark
        DataGridViewCellStyle9.SelectionForeColor = System.Drawing.SystemColors.HighlightText
        DataGridViewCellStyle9.WrapMode = System.Windows.Forms.DataGridViewTriState.[True]
        Me.historico.RowHeadersDefaultCellStyle = DataGridViewCellStyle9
        Me.historico.RowHeadersWidth = 4
        Me.historico.RowHeadersWidthSizeMode = System.Windows.Forms.DataGridViewRowHeadersWidthSizeMode.DisableResizing
        Me.historico.ScrollBars = System.Windows.Forms.ScrollBars.Vertical
        Me.historico.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect
        Me.historico.Size = New System.Drawing.Size(751, 279)
        Me.historico.TabIndex = 59
        Me.historico.TabStop = False
        '
        'aviso
        '
        Me.aviso.AutoSize = True
        Me.aviso.Location = New System.Drawing.Point(16, 577)
        Me.aviso.Name = "aviso"
        Me.aviso.Size = New System.Drawing.Size(39, 13)
        Me.aviso.TabIndex = 58
        Me.aviso.Text = "Label2"
        '
        'TabControl2
        '
        Me.TabControl2.Controls.Add(Me.TabPage1)
        Me.TabControl2.Controls.Add(Me.TabPage2)
        Me.TabControl2.Location = New System.Drawing.Point(12, 12)
        Me.TabControl2.Name = "TabControl2"
        Me.TabControl2.SelectedIndex = 0
        Me.TabControl2.Size = New System.Drawing.Size(774, 561)
        Me.TabControl2.TabIndex = 59
        '
        'TabPage1
        '
        Me.TabPage1.BackColor = System.Drawing.SystemColors.Control
        Me.TabPage1.Controls.Add(Me.atualizar)
        Me.TabPage1.Controls.Add(Me.filtros)
        Me.TabPage1.Controls.Add(Me.TabControl1)
        Me.TabPage1.Controls.Add(Me.Label1)
        Me.TabPage1.Controls.Add(Me.lista)
        Me.TabPage1.Location = New System.Drawing.Point(4, 22)
        Me.TabPage1.Name = "TabPage1"
        Me.TabPage1.Padding = New System.Windows.Forms.Padding(3)
        Me.TabPage1.Size = New System.Drawing.Size(766, 535)
        Me.TabPage1.TabIndex = 0
        Me.TabPage1.Text = "Solicitações CNES"
        '
        'TabPage2
        '
        Me.TabPage2.BackColor = System.Drawing.SystemColors.Control
        Me.TabPage2.Controls.Add(Me.TabControl3)
        Me.TabPage2.Controls.Add(Me.btBuscarMovimento)
        Me.TabPage2.Controls.Add(Me.dgMovimentos)
        Me.TabPage2.Location = New System.Drawing.Point(4, 22)
        Me.TabPage2.Name = "TabPage2"
        Me.TabPage2.Padding = New System.Windows.Forms.Padding(3)
        Me.TabPage2.Size = New System.Drawing.Size(766, 535)
        Me.TabPage2.TabIndex = 1
        Me.TabPage2.Text = "Movimentação equipes"
        '
        'TabControl3
        '
        Me.TabControl3.Controls.Add(Me.TabPage3)
        Me.TabControl3.Controls.Add(Me.TabPage4)
        Me.TabControl3.Location = New System.Drawing.Point(6, 235)
        Me.TabControl3.Name = "TabControl3"
        Me.TabControl3.SelectedIndex = 0
        Me.TabControl3.Size = New System.Drawing.Size(754, 297)
        Me.TabControl3.TabIndex = 60
        '
        'TabPage3
        '
        Me.TabPage3.BackColor = System.Drawing.SystemColors.Control
        Me.TabPage3.Controls.Add(Me.btSalvarMovimento)
        Me.TabPage3.Controls.Add(Me.GroupBox3)
        Me.TabPage3.Controls.Add(Me.GroupBox2)
        Me.TabPage3.Controls.Add(Me.GroupBox1)
        Me.TabPage3.Location = New System.Drawing.Point(4, 22)
        Me.TabPage3.Name = "TabPage3"
        Me.TabPage3.Padding = New System.Windows.Forms.Padding(3)
        Me.TabPage3.Size = New System.Drawing.Size(746, 271)
        Me.TabPage3.TabIndex = 0
        Me.TabPage3.Text = "Movimento"
        '
        'btSalvarMovimento
        '
        Me.btSalvarMovimento.Location = New System.Drawing.Point(619, 242)
        Me.btSalvarMovimento.Name = "btSalvarMovimento"
        Me.btSalvarMovimento.Size = New System.Drawing.Size(121, 23)
        Me.btSalvarMovimento.TabIndex = 72
        Me.btSalvarMovimento.Text = "Gravar movimento"
        Me.btSalvarMovimento.UseVisualStyleBackColor = True
        '
        'GroupBox3
        '
        Me.GroupBox3.Controls.Add(Me.tbConselho)
        Me.GroupBox3.Controls.Add(Me.Label12)
        Me.GroupBox3.Controls.Add(Me.Label9)
        Me.GroupBox3.Controls.Add(Me.NumericOutros)
        Me.GroupBox3.Controls.Add(Me.ComboBox1)
        Me.GroupBox3.Controls.Add(Me.Label10)
        Me.GroupBox3.Controls.Add(Me.Label8)
        Me.GroupBox3.Controls.Add(Me.NumericHosp)
        Me.GroupBox3.Controls.Add(Me.cbFormaContratoEstab)
        Me.GroupBox3.Controls.Add(Me.Label11)
        Me.GroupBox3.Controls.Add(Me.numericAMB)
        Me.GroupBox3.Controls.Add(Me.Label252)
        Me.GroupBox3.Controls.Add(Me.Label6)
        Me.GroupBox3.Controls.Add(Me.cbcbFormaContratoEmpreg)
        Me.GroupBox3.Controls.Add(Me.cbDetalhamento)
        Me.GroupBox3.Controls.Add(Me.Label7)
        Me.GroupBox3.Location = New System.Drawing.Point(427, 6)
        Me.GroupBox3.Name = "GroupBox3"
        Me.GroupBox3.Size = New System.Drawing.Size(313, 230)
        Me.GroupBox3.TabIndex = 71
        Me.GroupBox3.TabStop = False
        Me.GroupBox3.Text = "Vinculo"
        '
        'tbConselho
        '
        Me.tbConselho.CharacterCasing = System.Windows.Forms.CharacterCasing.Upper
        Me.tbConselho.Location = New System.Drawing.Point(115, 81)
        Me.tbConselho.Name = "tbConselho"
        Me.tbConselho.Size = New System.Drawing.Size(189, 20)
        Me.tbConselho.TabIndex = 65
        '
        'Label12
        '
        Me.Label12.AutoSize = True
        Me.Label12.Location = New System.Drawing.Point(112, 65)
        Me.Label12.Name = "Label12"
        Me.Label12.Size = New System.Drawing.Size(105, 13)
        Me.Label12.TabIndex = 64
        Me.Label12.Text = "Número de conselho"
        '
        'Label9
        '
        Me.Label9.AutoSize = True
        Me.Label9.Location = New System.Drawing.Point(73, 65)
        Me.Label9.Name = "Label9"
        Me.Label9.Size = New System.Drawing.Size(38, 13)
        Me.Label9.TabIndex = 5
        Me.Label9.Text = "Outros"
        '
        'NumericOutros
        '
        Me.NumericOutros.Location = New System.Drawing.Point(76, 81)
        Me.NumericOutros.Name = "NumericOutros"
        Me.NumericOutros.Size = New System.Drawing.Size(33, 20)
        Me.NumericOutros.TabIndex = 2
        '
        'ComboBox1
        '
        Me.ComboBox1.FormattingEnabled = True
        Me.ComboBox1.Location = New System.Drawing.Point(6, 41)
        Me.ComboBox1.Name = "ComboBox1"
        Me.ComboBox1.Size = New System.Drawing.Size(298, 21)
        Me.ComboBox1.TabIndex = 43
        '
        'Label10
        '
        Me.Label10.AutoSize = True
        Me.Label10.Location = New System.Drawing.Point(38, 65)
        Me.Label10.Name = "Label10"
        Me.Label10.Size = New System.Drawing.Size(32, 13)
        Me.Label10.TabIndex = 3
        Me.Label10.Text = "Hosp"
        '
        'Label8
        '
        Me.Label8.AutoSize = True
        Me.Label8.Location = New System.Drawing.Point(6, 25)
        Me.Label8.Name = "Label8"
        Me.Label8.Size = New System.Drawing.Size(29, 13)
        Me.Label8.TabIndex = 44
        Me.Label8.Text = "CBO"
        '
        'NumericHosp
        '
        Me.NumericHosp.Location = New System.Drawing.Point(41, 81)
        Me.NumericHosp.Name = "NumericHosp"
        Me.NumericHosp.Size = New System.Drawing.Size(33, 20)
        Me.NumericHosp.TabIndex = 1
        '
        'cbFormaContratoEstab
        '
        Me.cbFormaContratoEstab.FormattingEnabled = True
        Me.cbFormaContratoEstab.Location = New System.Drawing.Point(6, 123)
        Me.cbFormaContratoEstab.Name = "cbFormaContratoEstab"
        Me.cbFormaContratoEstab.Size = New System.Drawing.Size(298, 21)
        Me.cbFormaContratoEstab.TabIndex = 37
        '
        'Label11
        '
        Me.Label11.AutoSize = True
        Me.Label11.Location = New System.Drawing.Point(3, 65)
        Me.Label11.Name = "Label11"
        Me.Label11.Size = New System.Drawing.Size(28, 13)
        Me.Label11.TabIndex = 1
        Me.Label11.Text = "Amb"
        '
        'numericAMB
        '
        Me.numericAMB.Location = New System.Drawing.Point(6, 81)
        Me.numericAMB.Name = "numericAMB"
        Me.numericAMB.Size = New System.Drawing.Size(33, 20)
        Me.numericAMB.TabIndex = 0
        '
        'Label252
        '
        Me.Label252.AutoSize = True
        Me.Label252.Location = New System.Drawing.Point(3, 107)
        Me.Label252.Name = "Label252"
        Me.Label252.Size = New System.Drawing.Size(214, 13)
        Me.Label252.TabIndex = 38
        Me.Label252.Text = "Forma de contratação com estabelecimento"
        '
        'Label6
        '
        Me.Label6.AutoSize = True
        Me.Label6.Location = New System.Drawing.Point(3, 187)
        Me.Label6.Name = "Label6"
        Me.Label6.Size = New System.Drawing.Size(73, 13)
        Me.Label6.TabIndex = 42
        Me.Label6.Text = "Detalhamento"
        '
        'cbcbFormaContratoEmpreg
        '
        Me.cbcbFormaContratoEmpreg.FormattingEnabled = True
        Me.cbcbFormaContratoEmpreg.Location = New System.Drawing.Point(6, 163)
        Me.cbcbFormaContratoEmpreg.Name = "cbcbFormaContratoEmpreg"
        Me.cbcbFormaContratoEmpreg.Size = New System.Drawing.Size(298, 21)
        Me.cbcbFormaContratoEmpreg.TabIndex = 39
        '
        'cbDetalhamento
        '
        Me.cbDetalhamento.FormattingEnabled = True
        Me.cbDetalhamento.Location = New System.Drawing.Point(6, 203)
        Me.cbDetalhamento.Name = "cbDetalhamento"
        Me.cbDetalhamento.Size = New System.Drawing.Size(298, 21)
        Me.cbDetalhamento.TabIndex = 41
        '
        'Label7
        '
        Me.Label7.AutoSize = True
        Me.Label7.Location = New System.Drawing.Point(3, 147)
        Me.Label7.Name = "Label7"
        Me.Label7.Size = New System.Drawing.Size(193, 13)
        Me.Label7.TabIndex = 40
        Me.Label7.Text = "Forma de contratação com empregador"
        '
        'GroupBox2
        '
        Me.GroupBox2.Controls.Add(Me.Label5)
        Me.GroupBox2.Controls.Add(Me.cbNovaEquipe)
        Me.GroupBox2.Controls.Add(Me.Label4)
        Me.GroupBox2.Controls.Add(Me.cbEquipeAtual)
        Me.GroupBox2.Controls.Add(Me.DateTimePicker1)
        Me.GroupBox2.Controls.Add(Me.Label3)
        Me.GroupBox2.Location = New System.Drawing.Point(6, 96)
        Me.GroupBox2.Name = "GroupBox2"
        Me.GroupBox2.Size = New System.Drawing.Size(415, 167)
        Me.GroupBox2.TabIndex = 70
        Me.GroupBox2.TabStop = False
        Me.GroupBox2.Text = "Dados de Equipes"
        '
        'Label5
        '
        Me.Label5.AutoSize = True
        Me.Label5.Location = New System.Drawing.Point(3, 71)
        Me.Label5.Name = "Label5"
        Me.Label5.Size = New System.Drawing.Size(68, 13)
        Me.Label5.TabIndex = 69
        Me.Label5.Text = "Nova equipe"
        '
        'cbNovaEquipe
        '
        Me.cbNovaEquipe.FormattingEnabled = True
        Me.cbNovaEquipe.Location = New System.Drawing.Point(6, 86)
        Me.cbNovaEquipe.Name = "cbNovaEquipe"
        Me.cbNovaEquipe.Size = New System.Drawing.Size(401, 21)
        Me.cbNovaEquipe.TabIndex = 68
        '
        'Label4
        '
        Me.Label4.AutoSize = True
        Me.Label4.Location = New System.Drawing.Point(3, 29)
        Me.Label4.Name = "Label4"
        Me.Label4.Size = New System.Drawing.Size(66, 13)
        Me.Label4.TabIndex = 67
        Me.Label4.Text = "Equipe atual"
        '
        'cbEquipeAtual
        '
        Me.cbEquipeAtual.FormattingEnabled = True
        Me.cbEquipeAtual.Location = New System.Drawing.Point(6, 44)
        Me.cbEquipeAtual.Name = "cbEquipeAtual"
        Me.cbEquipeAtual.Size = New System.Drawing.Size(401, 21)
        Me.cbEquipeAtual.TabIndex = 66
        '
        'DateTimePicker1
        '
        Me.DateTimePicker1.Format = System.Windows.Forms.DateTimePickerFormat.[Short]
        Me.DateTimePicker1.Location = New System.Drawing.Point(9, 126)
        Me.DateTimePicker1.Name = "DateTimePicker1"
        Me.DateTimePicker1.Size = New System.Drawing.Size(101, 20)
        Me.DateTimePicker1.TabIndex = 64
        '
        'Label3
        '
        Me.Label3.AutoSize = True
        Me.Label3.Location = New System.Drawing.Point(6, 110)
        Me.Label3.Name = "Label3"
        Me.Label3.Size = New System.Drawing.Size(72, 13)
        Me.Label3.TabIndex = 65
        Me.Label3.Text = "Data de inicio"
        '
        'GroupBox1
        '
        Me.GroupBox1.Controls.Add(Me.tbNome)
        Me.GroupBox1.Controls.Add(Me.Label2)
        Me.GroupBox1.Controls.Add(Me.mtbCPF)
        Me.GroupBox1.Controls.Add(Me.tbCPF)
        Me.GroupBox1.Location = New System.Drawing.Point(6, 6)
        Me.GroupBox1.Name = "GroupBox1"
        Me.GroupBox1.Size = New System.Drawing.Size(415, 84)
        Me.GroupBox1.TabIndex = 69
        Me.GroupBox1.TabStop = False
        Me.GroupBox1.Text = "Identificação"
        '
        'tbNome
        '
        Me.tbNome.CharacterCasing = System.Windows.Forms.CharacterCasing.Upper
        Me.tbNome.Location = New System.Drawing.Point(101, 44)
        Me.tbNome.Name = "tbNome"
        Me.tbNome.Size = New System.Drawing.Size(306, 20)
        Me.tbNome.TabIndex = 63
        '
        'Label2
        '
        Me.Label2.AutoSize = True
        Me.Label2.Location = New System.Drawing.Point(98, 28)
        Me.Label2.Name = "Label2"
        Me.Label2.Size = New System.Drawing.Size(35, 13)
        Me.Label2.TabIndex = 62
        Me.Label2.Text = "Nome"
        '
        'mtbCPF
        '
        Me.mtbCPF.Location = New System.Drawing.Point(6, 44)
        Me.mtbCPF.Mask = "000,000,000-00"
        Me.mtbCPF.Name = "mtbCPF"
        Me.mtbCPF.Size = New System.Drawing.Size(88, 20)
        Me.mtbCPF.TabIndex = 61
        '
        'tbCPF
        '
        Me.tbCPF.AutoSize = True
        Me.tbCPF.Location = New System.Drawing.Point(3, 28)
        Me.tbCPF.Name = "tbCPF"
        Me.tbCPF.Size = New System.Drawing.Size(27, 13)
        Me.tbCPF.TabIndex = 60
        Me.tbCPF.Text = "CPF"
        '
        'TabPage4
        '
        Me.TabPage4.BackColor = System.Drawing.SystemColors.Control
        Me.TabPage4.Controls.Add(Me.historicoMovimentos)
        Me.TabPage4.Location = New System.Drawing.Point(4, 22)
        Me.TabPage4.Name = "TabPage4"
        Me.TabPage4.Padding = New System.Windows.Forms.Padding(3)
        Me.TabPage4.Size = New System.Drawing.Size(746, 271)
        Me.TabPage4.TabIndex = 1
        Me.TabPage4.Text = "Histórico"
        '
        'historicoMovimentos
        '
        Me.historicoMovimentos.AllowUserToAddRows = False
        Me.historicoMovimentos.AllowUserToDeleteRows = False
        Me.historicoMovimentos.AllowUserToOrderColumns = True
        Me.historicoMovimentos.AllowUserToResizeRows = False
        Me.historicoMovimentos.Anchor = System.Windows.Forms.AnchorStyles.Top
        Me.historicoMovimentos.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill
        Me.historicoMovimentos.BackgroundColor = System.Drawing.Color.FromArgb(CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer))
        Me.historicoMovimentos.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.historicoMovimentos.ClipboardCopyMode = System.Windows.Forms.DataGridViewClipboardCopyMode.EnableWithoutHeaderText
        DataGridViewCellStyle10.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle10.BackColor = System.Drawing.SystemColors.Control
        DataGridViewCellStyle10.Font = New System.Drawing.Font("Microsoft Sans Serif", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        DataGridViewCellStyle10.ForeColor = System.Drawing.SystemColors.WindowText
        DataGridViewCellStyle10.SelectionBackColor = System.Drawing.SystemColors.Highlight
        DataGridViewCellStyle10.SelectionForeColor = System.Drawing.SystemColors.HighlightText
        DataGridViewCellStyle10.WrapMode = System.Windows.Forms.DataGridViewTriState.[True]
        Me.historicoMovimentos.ColumnHeadersDefaultCellStyle = DataGridViewCellStyle10
        Me.historicoMovimentos.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize
        Me.historicoMovimentos.Cursor = System.Windows.Forms.Cursors.Hand
        DataGridViewCellStyle11.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle11.BackColor = System.Drawing.Color.FromArgb(CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer))
        DataGridViewCellStyle11.Font = New System.Drawing.Font("Calibri", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        DataGridViewCellStyle11.ForeColor = System.Drawing.Color.White
        DataGridViewCellStyle11.SelectionBackColor = System.Drawing.Color.OrangeRed
        DataGridViewCellStyle11.SelectionForeColor = System.Drawing.SystemColors.Window
        DataGridViewCellStyle11.WrapMode = System.Windows.Forms.DataGridViewTriState.[False]
        Me.historicoMovimentos.DefaultCellStyle = DataGridViewCellStyle11
        Me.historicoMovimentos.EditMode = System.Windows.Forms.DataGridViewEditMode.EditOnF2
        Me.historicoMovimentos.Location = New System.Drawing.Point(-2, -4)
        Me.historicoMovimentos.MultiSelect = False
        Me.historicoMovimentos.Name = "historicoMovimentos"
        Me.historicoMovimentos.ReadOnly = True
        Me.historicoMovimentos.RowHeadersBorderStyle = System.Windows.Forms.DataGridViewHeaderBorderStyle.Sunken
        DataGridViewCellStyle12.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle12.BackColor = System.Drawing.SystemColors.Control
        DataGridViewCellStyle12.Font = New System.Drawing.Font("Microsoft Sans Serif", 8.25!)
        DataGridViewCellStyle12.ForeColor = System.Drawing.SystemColors.WindowText
        DataGridViewCellStyle12.SelectionBackColor = System.Drawing.SystemColors.ControlDark
        DataGridViewCellStyle12.SelectionForeColor = System.Drawing.SystemColors.HighlightText
        DataGridViewCellStyle12.WrapMode = System.Windows.Forms.DataGridViewTriState.[True]
        Me.historicoMovimentos.RowHeadersDefaultCellStyle = DataGridViewCellStyle12
        Me.historicoMovimentos.RowHeadersWidth = 4
        Me.historicoMovimentos.RowHeadersWidthSizeMode = System.Windows.Forms.DataGridViewRowHeadersWidthSizeMode.DisableResizing
        Me.historicoMovimentos.ScrollBars = System.Windows.Forms.ScrollBars.Vertical
        Me.historicoMovimentos.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect
        Me.historicoMovimentos.Size = New System.Drawing.Size(751, 279)
        Me.historicoMovimentos.TabIndex = 60
        Me.historicoMovimentos.TabStop = False
        '
        'btBuscarMovimento
        '
        Me.btBuscarMovimento.Location = New System.Drawing.Point(6, 6)
        Me.btBuscarMovimento.Name = "btBuscarMovimento"
        Me.btBuscarMovimento.Size = New System.Drawing.Size(116, 23)
        Me.btBuscarMovimento.TabIndex = 57
        Me.btBuscarMovimento.Text = "Buscar solicitações"
        Me.btBuscarMovimento.UseVisualStyleBackColor = True
        '
        'dgMovimentos
        '
        Me.dgMovimentos.AllowUserToAddRows = False
        Me.dgMovimentos.AllowUserToDeleteRows = False
        Me.dgMovimentos.AllowUserToOrderColumns = True
        Me.dgMovimentos.AllowUserToResizeRows = False
        Me.dgMovimentos.Anchor = System.Windows.Forms.AnchorStyles.None
        Me.dgMovimentos.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill
        Me.dgMovimentos.BackgroundColor = System.Drawing.Color.FromArgb(CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer))
        Me.dgMovimentos.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.dgMovimentos.ClipboardCopyMode = System.Windows.Forms.DataGridViewClipboardCopyMode.EnableWithoutHeaderText
        DataGridViewCellStyle13.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle13.BackColor = System.Drawing.SystemColors.Control
        DataGridViewCellStyle13.Font = New System.Drawing.Font("Microsoft Sans Serif", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        DataGridViewCellStyle13.ForeColor = System.Drawing.SystemColors.WindowText
        DataGridViewCellStyle13.SelectionBackColor = System.Drawing.SystemColors.Highlight
        DataGridViewCellStyle13.SelectionForeColor = System.Drawing.SystemColors.HighlightText
        DataGridViewCellStyle13.WrapMode = System.Windows.Forms.DataGridViewTriState.[True]
        Me.dgMovimentos.ColumnHeadersDefaultCellStyle = DataGridViewCellStyle13
        Me.dgMovimentos.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize
        Me.dgMovimentos.Cursor = System.Windows.Forms.Cursors.Arrow
        DataGridViewCellStyle14.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle14.BackColor = System.Drawing.Color.FromArgb(CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer), CType(CType(64, Byte), Integer))
        DataGridViewCellStyle14.Font = New System.Drawing.Font("Calibri", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        DataGridViewCellStyle14.ForeColor = System.Drawing.Color.White
        DataGridViewCellStyle14.SelectionBackColor = System.Drawing.Color.OrangeRed
        DataGridViewCellStyle14.SelectionForeColor = System.Drawing.SystemColors.Window
        DataGridViewCellStyle14.WrapMode = System.Windows.Forms.DataGridViewTriState.[False]
        Me.dgMovimentos.DefaultCellStyle = DataGridViewCellStyle14
        Me.dgMovimentos.EditMode = System.Windows.Forms.DataGridViewEditMode.EditOnF2
        Me.dgMovimentos.Location = New System.Drawing.Point(6, 35)
        Me.dgMovimentos.MultiSelect = False
        Me.dgMovimentos.Name = "dgMovimentos"
        Me.dgMovimentos.ReadOnly = True
        Me.dgMovimentos.RowHeadersBorderStyle = System.Windows.Forms.DataGridViewHeaderBorderStyle.Sunken
        DataGridViewCellStyle15.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft
        DataGridViewCellStyle15.BackColor = System.Drawing.SystemColors.Control
        DataGridViewCellStyle15.Font = New System.Drawing.Font("Microsoft Sans Serif", 8.25!)
        DataGridViewCellStyle15.ForeColor = System.Drawing.SystemColors.WindowText
        DataGridViewCellStyle15.SelectionBackColor = System.Drawing.SystemColors.ControlDark
        DataGridViewCellStyle15.SelectionForeColor = System.Drawing.SystemColors.HighlightText
        DataGridViewCellStyle15.WrapMode = System.Windows.Forms.DataGridViewTriState.[True]
        Me.dgMovimentos.RowHeadersDefaultCellStyle = DataGridViewCellStyle15
        Me.dgMovimentos.RowHeadersWidth = 4
        Me.dgMovimentos.RowHeadersWidthSizeMode = System.Windows.Forms.DataGridViewRowHeadersWidthSizeMode.DisableResizing
        Me.dgMovimentos.ScrollBars = System.Windows.Forms.ScrollBars.Vertical
        Me.dgMovimentos.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect
        Me.dgMovimentos.Size = New System.Drawing.Size(754, 194)
        Me.dgMovimentos.TabIndex = 58
        Me.dgMovimentos.TabStop = False
        '
        'FormCNESConsultaOnline
        '
        Me.ClientSize = New System.Drawing.Size(799, 599)
        Me.Controls.Add(Me.TabControl2)
        Me.Controls.Add(Me.aviso)
        Me.Icon = CType(resources.GetObject("$this.Icon"), System.Drawing.Icon)
        Me.MaximizeBox = False
        Me.Name = "FormCNESConsultaOnline"
        CType(Me.lista, System.ComponentModel.ISupportInitialize).EndInit()
        Me.TabControl1.ResumeLayout(False)
        Me.TabPageIdentificacao.ResumeLayout(False)
        Me.TabPageIdentificacao.PerformLayout()
        Me.TabPageProfissionais.ResumeLayout(False)
        CType(Me.profissionais, System.ComponentModel.ISupportInitialize).EndInit()
        Me.TabPageHistorico.ResumeLayout(False)
        CType(Me.historico, System.ComponentModel.ISupportInitialize).EndInit()
        Me.TabControl2.ResumeLayout(False)
        Me.TabPage1.ResumeLayout(False)
        Me.TabPage1.PerformLayout()
        Me.TabPage2.ResumeLayout(False)
        Me.TabControl3.ResumeLayout(False)
        Me.TabPage3.ResumeLayout(False)
        Me.GroupBox3.ResumeLayout(False)
        Me.GroupBox3.PerformLayout()
        CType(Me.NumericOutros, System.ComponentModel.ISupportInitialize).EndInit()
        CType(Me.NumericHosp, System.ComponentModel.ISupportInitialize).EndInit()
        CType(Me.numericAMB, System.ComponentModel.ISupportInitialize).EndInit()
        Me.GroupBox2.ResumeLayout(False)
        Me.GroupBox2.PerformLayout()
        Me.GroupBox1.ResumeLayout(False)
        Me.GroupBox1.PerformLayout()
        Me.TabPage4.ResumeLayout(False)
        CType(Me.historicoMovimentos, System.ComponentModel.ISupportInitialize).EndInit()
        CType(Me.dgMovimentos, System.ComponentModel.ISupportInitialize).EndInit()
        Me.ResumeLayout(False)
        Me.PerformLayout()

    End Sub

    Private Sub FormCNESConsultaOnline_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        CarregarDadosIniciaisAsync()
    End Sub

    Private Async Sub CarregarDadosIniciaisAsync()
        Await CarregarSolicitacoesAsync()
        If IsDisposed Then Return
        Await CarregarMovimentacoesAsync()
    End Sub
End Class
