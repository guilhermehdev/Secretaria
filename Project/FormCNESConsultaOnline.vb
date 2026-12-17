Option Strict On
Imports System.Net.Http
Imports System.Threading
Imports System.Threading.Tasks
Imports Google.Apis.Auth.OAuth2.Responses
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Friend NotInheritable Class FormCNESConsultaOnline
    Inherits Form

    Private ReadOnly consulta As New CnesConsultaGoogle()
    Private ReadOnly lista As DataGridView = Grade()
    Private ReadOnly profissionais As DataGridView = Grade()
    Private ReadOnly filtros As New TextBox With {.Width = 255, .AccessibleName = "Filtrar por protocolo ou unidade"}
    Private ReadOnly atualizar As New Button With {.Text = "Buscar solicitações", .AutoSize = True}
    Private ReadOnly abrir As New Button With {.Text = "Ver detalhes", .AutoSize = True, .Enabled = False}
    Private ReadOnly aviso As New Label With {.AutoSize = True, .Padding = New Padding(8), .Text = "Consulta somente leitura. Clique em Buscar solicitações."}
    Private ReadOnly respostas As New TextBox With {.Dock = DockStyle.Fill, .Multiline = True, .ReadOnly = True, .ScrollBars = ScrollBars.Both, .WordWrap = False}
    Private ReadOnly tempoVida As New CancellationTokenSource()
    Private itens As New List(Of CnesSolicitacao)
    Private ocupado As Boolean

    Public Sub New()
        Text = "Solicitações CNES recebidas"
        StartPosition = FormStartPosition.CenterParent
        Size = New Size(1100, 700)
        MinimumSize = New Size(680, 490)
        Dim raiz As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 3, .Padding = New Padding(10)}
        raiz.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        raiz.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        raiz.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Dim barra As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .AutoSize = True, .WrapContents = True}
        barra.Controls.AddRange(New Control() {atualizar, abrir, New Label With {.Text = "Protocolo ou unidade:", .AutoSize = True, .Padding = New Padding(6)}, filtros})

        Colunas(lista, "Protocolo", "Recebido em", "Unidade", "Tipo", "Vínculos")
        Colunas(profissionais, "CPF", "Nome completo", "CBO", "Conselho", "Horas", "Estabelecimento", "Empregador", "Detalhamento", "CNPJ empregador")
        Dim abas As New TabControl With {.Dock = DockStyle.Fill}
        Dim pagina1 As New TabPage("Dados da unidade e respostas")
        Dim pagina2 As New TabPage("Profissionais vinculados")
        pagina1.Controls.Add(respostas)
        pagina2.Controls.Add(profissionais)
        abas.TabPages.AddRange(New TabPage() {pagina1, pagina2})

        Dim centro As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 2}
        centro.RowStyles.Add(New RowStyle(SizeType.Percent, 45))
        centro.RowStyles.Add(New RowStyle(SizeType.Percent, 55))
        centro.Controls.Add(lista, 0, 0)
        centro.Controls.Add(abas, 0, 1)
        raiz.Controls.Add(barra, 0, 0)
        raiz.Controls.Add(centro, 0, 1)
        raiz.Controls.Add(aviso, 0, 2)
        Controls.Add(raiz)
        AddHandler atualizar.Click, AddressOf Buscar
        AddHandler abrir.Click, AddressOf Detalhar
        AddHandler lista.CellDoubleClick, Sub(s, e)
                                           If e.RowIndex >= 0 Then Detalhar(s, e)
                                       End Sub
        AddHandler lista.SelectionChanged, Sub(s, e)
                                               LimparDetalhes()
                                               abrir.Enabled = Not ocupado AndAlso lista.SelectedRows.Count = 1
                                           End Sub
        AddHandler filtros.TextChanged, Sub(s, e) Filtrar()
        AddHandler FormClosed, Sub(s, e) tempoVida.Cancel()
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

    Private Sub LimparDetalhes()
        respostas.Clear()
        profissionais.Rows.Clear()
    End Sub

    Private Sub Filtrar()
        LimparDetalhes()
        lista.Rows.Clear()
        Dim busca = filtros.Text.Trim()
        For Each item In itens
            If item.Protocolo.IndexOf(busca, StringComparison.OrdinalIgnoreCase) < 0 AndAlso item.Unidade.IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) < 0 Then Continue For
            lista.Rows(lista.Rows.Add(item.Protocolo, item.Recebido, item.Unidade, item.Tipo, item.Vinculos)).Tag = item
        Next
        lista.ClearSelection()
        aviso.Text = lista.Rows.Count.ToString() & " solicitação(ões). Selecione uma para ver os detalhes."
    End Sub

    Private Async Sub Buscar(sender As Object, e As EventArgs)
        Await ExecutarAsync(Async Function(ct)
                                itens.Clear()
                                lista.Rows.Clear()
                                LimparDetalhes()
                                aviso.Text = "Buscando as solicitações no Google Sheets…"
                                itens = Await consulta.ListarAsync(ct)
                                If Not IsDisposed Then Filtrar()
                            End Function)
    End Sub

    Private Async Sub Detalhar(sender As Object, e As EventArgs)
        If ocupado OrElse lista.SelectedRows.Count <> 1 Then Return
        Dim item = DirectCast(lista.SelectedRows(0).Tag, CnesSolicitacao)
        Await ExecutarAsync(Async Function(ct)
                                LimparDetalhes()
                                aviso.Text = "Carregando os dados da solicitação…"
                                Dim detalhe = Await consulta.DetalharAsync(item, ct)
                                If IsDisposed Then Return
                                Dim texto = detalhe.Respostas
                                If Not String.IsNullOrWhiteSpace(texto) Then
                                    Try
                                        texto = JToken.Parse(texto).ToString(Formatting.Indented)
                                    Catch ex As JsonReaderException
                                        ' Preserva a resposta original se ela não for JSON.
                                    End Try
                                End If
                                respostas.Text = String.Join(Environment.NewLine, {"Protocolo: " & item.Protocolo,
                                    "Unidade: " & item.Unidade, "Recebido em: " & item.Recebido, item.Tipo & ": " & detalhe.Documento,
                                    "Endereço: " & detalhe.Endereco, "", "Respostas completas", texto})
                                For Each prof In detalhe.Profissionais
                                    profissionais.Rows.Add(prof.Cast(Of Object)().ToArray())
                                Next
                                aviso.Text = detalhe.Profissionais.Count.ToString() & " vínculo(s) confirmados na planilha."
                            End Function)
    End Sub

    Private Async Function ExecutarAsync(acao As Func(Of CancellationToken, Task)) As Task
        If ocupado Then Return
        ocupado = True
        atualizar.Enabled = False
        abrir.Enabled = False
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
                abrir.Enabled = lista.SelectedRows.Count = 1
                UseWaitCursor = False
            End If
        End Try
    End Function
End Class
