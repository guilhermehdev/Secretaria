Option Strict On
Imports System.Globalization
Imports System.IO
Imports System.Net.Http
Imports System.Net.Http.Headers
Imports System.Threading
Imports System.Threading.Tasks
Imports Google.Apis.Auth.OAuth2
Imports Google.Apis.Auth.OAuth2.Flows
Imports Google.Apis.Util.Store
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Friend NotInheritable Class CnesSolicitacao
    Public Property Linha As Integer
    Public Property Id As String
    Public Property Protocolo As String
    Public Property Recebido As String
    Public Property Unidade As String
    Public Property Tipo As String
    Public Property Vinculos As String
    Public Property Contato As String
    Public Property Telefone As String
End Class

Friend NotInheritable Class CnesDetalhe
    Public Property Documento As String
    Public Property Endereco As String
    Public Property Respostas As String
    Public ReadOnly Property Profissionais As New List(Of String())
End Class

Friend NotInheritable Class CnesMovimentacao
    Public Property Linha As Integer
    Public Property Protocolo As String
    Public Property RegistradoEm As String
    Public Property Cpf As String
    Public Property Nome As String
    Public Property DataInicio As String
    Public Property EquipeAtualUnidade As String
    Public Property EquipeAtualNome As String
    Public Property EquipeAtualIne As String
    Public Property EquipeAtualCnes As String
    Public Property NovaEquipeUnidade As String
    Public Property NovaEquipeNome As String
    Public Property NovaEquipeIne As String
    Public Property NovaEquipeCnes As String
    Public Property CboCodigo As String
    Public Property CboDescricao As String
    Public Property NumeroConselho As String
    Public Property CargaHorariaSemanal As Decimal
    Public Property FormaContratoEstabelecimentoCodigo As String
    Public Property FormaContratoEstabelecimentoDescricao As String
    Public Property FormaContratoEmpregadorCodigo As String
    Public Property FormaContratoEmpregadorDescricao As String
    Public Property DetalhamentoCodigo As String
    Public Property DetalhamentoDescricao As String
    Public Property JsonOriginal As String

    Public ReadOnly Property Chave As String
        Get
            Return If(Protocolo, String.Empty).Trim() & "|" & If(Cpf, String.Empty).Trim()
        End Get
    End Property
End Class

Friend NotInheritable Class CnesConsultaGoogle
    Private Const Planilha As String = "1ivDACdyLEbARic2CbB7dgFBM8tEGGFJlD3PeJxyRit4"
    Private Const PlanilhaMovimentacoes As String = "15l89wJWOQcjW2kAFJDIqdeZOAVWpbnPaweVqM8O_cXI"
    Private Const Escopo As String = "https://www.googleapis.com/auth/spreadsheets.readonly"
    Private Shared ReadOnly Http As New HttpClient(New HttpClientHandler With {.AllowAutoRedirect = False}) With {.Timeout = TimeSpan.FromSeconds(30)}
    Private ReadOnly cliente As HttpClient
    Private ReadOnly tokenProvider As Func(Of CancellationToken, Task(Of String))
    Private autorizacao As UserCredential

    Public Sub New()
        Me.New(Http, Nothing)
    End Sub

    Friend Sub New(cliente As HttpClient, tokenProvider As Func(Of CancellationToken, Task(Of String)))
        Me.cliente = cliente
        Me.tokenProvider = If(tokenProvider, AddressOf TokenAsync)
    End Sub

    Friend Shared ReadOnly Property ArquivoOAuth As String
        Get
            Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Secretaria", "CNES", "oauth-desktop.json")
        End Get
    End Property

    Friend Shared ReadOnly Property PastaTokensOAuth As String
        Get
            Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Secretaria", "CNES", "oauth-tokens")
        End Get
    End Property

    Private Async Function TokenAsync(ct As CancellationToken) As Task(Of String)
        If autorizacao Is Nothing Then
            If Not File.Exists(ArquivoOAuth) Then Throw New InvalidOperationException("O acesso ainda não foi configurado. Peça ao administrador o arquivo OAuth do aplicativo para computador.")
            Dim installed = TryCast(JObject.Parse(File.ReadAllText(ArquivoOAuth))("installed"), JObject)
            If installed Is Nothing OrElse String.IsNullOrWhiteSpace(CStr(installed("client_id"))) OrElse String.IsNullOrWhiteSpace(CStr(installed("client_secret"))) Then
                Throw New InvalidOperationException("A configuração precisa ser de um cliente OAuth para aplicativo de computador.")
            End If
            Dim init As New GoogleAuthorizationCodeFlow.Initializer With {
                .ClientSecrets = New ClientSecrets With {.ClientId = CStr(installed("client_id")), .ClientSecret = CStr(installed("client_secret"))},
                .Scopes = {Escopo}
            }
            autorizacao = Await GoogleWebAuthorizationBroker.AuthorizeAsync(
                init,
                {Escopo},
                "secretaria-cnes",
                True,
                ct,
                New FileDataStore(PastaTokensOAuth, True)
            ).ConfigureAwait(False)
        End If
        Return Await autorizacao.GetAccessTokenForRequestAsync(Nothing, ct).ConfigureAwait(False)
    End Function

    Private Async Function LerPlanilhaAsync(planilhaId As String,
                                             ct As CancellationToken,
                                             ParamArray intervalos As String()) As Task(Of JArray())
        Dim url = "https://sheets.googleapis.com/v4/spreadsheets/" & planilhaId & "/values:batchGet?valueRenderOption=FORMATTED_VALUE&majorDimension=ROWS&" &
            String.Join("&", intervalos.Select(Function(i) "ranges=" & Uri.EscapeDataString(i)))
        Using req As New HttpRequestMessage(HttpMethod.Get, url)
            req.Headers.Authorization = New AuthenticationHeaderValue("Bearer", Await tokenProvider(ct).ConfigureAwait(False))
            Using resp = Await cliente.SendAsync(req, ct).ConfigureAwait(False)
                Select Case CInt(resp.StatusCode)
                    Case 401
                        autorizacao = Nothing
                        Throw New InvalidOperationException("A sessão Google expirou. Tente buscar novamente.")
                    Case 403, 404
                        autorizacao = Nothing
                        Throw New InvalidOperationException("Não foi possível acessar a planilha oficial. Use uma conta autorizada e confira se a API Google Sheets está habilitada.")
                    Case 429
                        Throw New InvalidOperationException("O Google limitou as consultas. Tente novamente em instantes.")
                End Select
                resp.EnsureSuccessStatusCode()
                Dim obj = JObject.Parse(Await resp.Content.ReadAsStringAsync().ConfigureAwait(False))
                Dim dados = TryCast(obj("valueRanges"), JArray)
                If dados Is Nothing OrElse dados.Count <> intervalos.Length Then Throw New InvalidOperationException("A resposta da planilha está incompleta.")
                Return dados.Select(Function(d) If(TryCast(d("values"), JArray), New JArray())).ToArray()
            End Using
        End Using
    End Function

    Private Async Function LerAsync(ct As CancellationToken,
                                    ParamArray intervalos As String()) As Task(Of JArray())
        Return Await LerPlanilhaAsync(Planilha, ct, intervalos).ConfigureAwait(False)
    End Function

    Private Shared Function Valor(linhas As JArray, l As Integer, col As Integer) As String
        If l < 0 OrElse l >= linhas.Count Then Return ""
        Dim linha = TryCast(linhas(l), JArray)
        If linha Is Nothing OrElse col >= linha.Count OrElse linha(col).Type = JTokenType.Null Then Return ""
        Return linha(col).ToString()
    End Function

    Private Shared Sub Cabecalho(linhas As JArray, esperado As String, Optional coluna As Integer = 0)
        If Not String.Equals(Valor(linhas, 0, coluna), esperado, StringComparison.Ordinal) Then
            Throw New InvalidOperationException("A estrutura da planilha oficial mudou. Nenhuma solicitação foi carregada.")
        End If
    End Sub

    Public Async Function ListarAsync(ct As CancellationToken) As Task(Of List(Of CnesSolicitacao))
        Dim v = Await LerAsync(ct, "Unidades!A1:A", "Unidades!C1:D", "Unidades!F1:F", "Unidades!H1:H", "Unidades!J1:J", "Unidades!K1:K").ConfigureAwait(False)
        Cabecalho(v(0), "ID interno")
        Cabecalho(v(1), "Recebido em")
        Cabecalho(v(1), "Tipo de documento", 1)
        Cabecalho(v(2), "Nome da unidade")
        Cabecalho(v(3), "Quantidade de vínculos")
        Cabecalho(v(4), "Respostas completas")
        Cabecalho(v(5), "Protocolo")
        Dim itens As New List(Of CnesSolicitacao)
        For i = v(0).Count - 1 To 1 Step -1
            Dim id = Valor(v(0), i, 0)
            If id.Length = 0 Then Continue For
            itens.Add(New CnesSolicitacao With {.Linha = i + 1, .Id = id, .Recebido = Valor(v(1), i, 0),
                .Tipo = Valor(v(1), i, 1), .Unidade = Valor(v(2), i, 0), .Vinculos = Valor(v(3), i, 0),
                .Contato = ExtrairContato(Valor(v(4), i, 0)),
                .Telefone = ExtrairTelefone(Valor(v(4), i, 0)), .Protocolo = Valor(v(5), i, 0)})
        Next
        Return itens
    End Function

    Public Async Function ListarMovimentacoesAsync(ct As CancellationToken) As Task(Of List(Of CnesMovimentacao))
        Dim v = Await LerPlanilhaAsync(PlanilhaMovimentacoes, ct, "Movimentações!S1:S").ConfigureAwait(False)
        Cabecalho(v(0), "Respostas completas (JSON)")

        Dim itens As New List(Of CnesMovimentacao)
        For i = 1 To v(0).Count - 1
            Dim json = Valor(v(0), i, 0)
            If String.IsNullOrWhiteSpace(json) Then Continue For

            Dim raiz As JObject
            Try
                raiz = JObject.Parse(json)
            Catch ex As JsonReaderException
                Throw New InvalidOperationException("O JSON da movimentação na linha " & (i + 1).ToString(CultureInfo.InvariantCulture) & " é inválido.", ex)
            End Try

            Dim profissionais = TryCast(raiz("profissionais"), JArray)
            If profissionais Is Nothing OrElse profissionais.Count = 0 Then Continue For

            For Each profissional As JObject In profissionais.OfType(Of JObject)()
                Dim item As New CnesMovimentacao With {
                    .Linha = i + 1,
                    .Protocolo = TextoJson(raiz, "protocolo"),
                    .RegistradoEm = TextoJson(raiz, "registradoEm"),
                    .Cpf = TextoJson(profissional, "cpf"),
                    .Nome = TextoJson(profissional, "nome"),
                    .DataInicio = TextoJson(profissional, "dataInicio"),
                    .EquipeAtualUnidade = TextoJson(profissional, "equipeAtual", "unidade"),
                    .EquipeAtualNome = TextoJson(profissional, "equipeAtual", "nome"),
                    .EquipeAtualIne = TextoJson(profissional, "equipeAtual", "ine"),
                    .EquipeAtualCnes = TextoJson(profissional, "equipeAtual", "cnes"),
                    .NovaEquipeUnidade = TextoJson(profissional, "novaEquipe", "unidade"),
                    .NovaEquipeNome = TextoJson(profissional, "novaEquipe", "nome"),
                    .NovaEquipeIne = TextoJson(profissional, "novaEquipe", "ine"),
                    .NovaEquipeCnes = TextoJson(profissional, "novaEquipe", "cnes"),
                    .CboCodigo = TextoJson(profissional, "cbo", "codigo"),
                    .CboDescricao = TextoJson(profissional, "cbo", "descricao"),
                    .NumeroConselho = TextoNumeroConselho(profissional),
                    .FormaContratoEstabelecimentoCodigo = TextoJson(profissional, "vinculo", "estabelecimento", "codigo"),
                    .FormaContratoEstabelecimentoDescricao = TextoJson(profissional, "vinculo", "estabelecimento", "descricao"),
                    .FormaContratoEmpregadorCodigo = TextoJson(profissional, "vinculo", "empregador", "codigo"),
                    .FormaContratoEmpregadorDescricao = TextoJson(profissional, "vinculo", "empregador", "descricao"),
                    .DetalhamentoCodigo = TextoJson(profissional, "vinculo", "detalhamento", "codigo"),
                    .DetalhamentoDescricao = TextoJson(profissional, "vinculo", "detalhamento", "descricao"),
                    .JsonOriginal = json
                }

                Dim carga = profissional("cargaHorariaSemanal")
                If carga IsNot Nothing AndAlso carga.Type <> JTokenType.Null Then
                    Dim cargaHoraria As Decimal
                    If Decimal.TryParse(carga.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, cargaHoraria) Then
                        item.CargaHorariaSemanal = cargaHoraria
                    End If
                End If

                itens.Add(item)
            Next
        Next

        Return itens
    End Function

    Private Shared Function TextoJson(objeto As JObject, ParamArray caminho As String()) As String
        Dim atual As JToken = objeto
        For Each parte In caminho
            If atual Is Nothing OrElse atual.Type <> JTokenType.Object Then Return String.Empty
            atual = atual(parte)
        Next

        If atual Is Nothing OrElse atual.Type = JTokenType.Null Then Return String.Empty
        Return atual.ToString().Trim()
    End Function

    Private Shared Function TextoNumeroConselho(profissional As JObject) As String
        For Each nome In New String() {"numeroConselho", "numeroDoConselho", "numero_conselho", "conselho"}
            Dim valor = TextoJson(profissional, nome)
            If Not String.IsNullOrWhiteSpace(valor) Then Return valor
        Next

        Return TextoJson(profissional, "conselho", "numero")
    End Function

    Private Shared Function ExtrairContato(respostas As String) As String
        Return ExtrairRespostaCampo(respostas, "pessoa de contato")
    End Function

    Private Shared Function ExtrairTelefone(respostas As String) As String
        Return ExtrairRespostaCampo(respostas, "telefone")
    End Function

    Private Shared Function ExtrairRespostaCampo(respostas As String, trechoCampo As String) As String
        If String.IsNullOrWhiteSpace(respostas) Then Return String.Empty

        Try
            Dim token = JToken.Parse(respostas)
            Dim itens As IEnumerable(Of JToken)
            If token.Type = JTokenType.Array Then
                itens = token.Children()
            Else
                itens = New JToken() {token}
            End If
            For Each item In itens
                Dim objeto = TryCast(item, JObject)
                If objeto Is Nothing Then Continue For

                Dim campo = If(objeto("campo"), Nothing)
                If campo Is Nothing OrElse campo.ToString().IndexOf(trechoCampo, StringComparison.OrdinalIgnoreCase) < 0 Then Continue For

                Dim resposta = objeto("resposta")
                If resposta Is Nothing OrElse resposta.Type = JTokenType.Null Then Return String.Empty
                Return resposta.ToString().Trim()
            Next
        Catch ex As JsonReaderException
            ' Mantém a lista carregável se a resposta antiga não estiver em JSON.
        End Try

        Return String.Empty
    End Function

    Public Async Function DetalharAsync(item As CnesSolicitacao, ct As CancellationToken) As Task(Of CnesDetalhe)
        Dim n = item.Linha.ToString(CultureInfo.InvariantCulture)
        Dim v = Await LerAsync(ct, "Unidades!A" & n & ":K" & n, "Profissionais!A1:A", "Unidades!A1:K1", "Profissionais!B1:J1").ConfigureAwait(False)
        If Valor(v(0), 0, 0) <> item.Id OrElse Valor(v(0), 0, 10) <> item.Protocolo Then
            Throw New InvalidOperationException("A posição da solicitação mudou. Atualize a lista e tente novamente.")
        End If
        Cabecalho(v(1), "ID da solicitação")
        Cabecalho(v(2), "Documento da unidade", 4)
        Cabecalho(v(2), "Endereço da unidade", 6)
        Cabecalho(v(2), "Respostas completas", 9)
        Dim campos = {"CPF", "Nome completo", "CBO", "Número do conselho", "Horas semanais", "Com o estabelecimento", "Com o empregador", "Detalhamento", "CNPJ do empregador quando exigido"}
        For j = 0 To campos.Length - 1
            Cabecalho(v(3), campos(j), j)
        Next
        Dim detalhe As New CnesDetalhe With {.Documento = Valor(v(0), 0, 4), .Endereco = Valor(v(0), 0, 6), .Respostas = Valor(v(0), 0, 9)}
        Dim linhas = Enumerable.Range(1, Math.Max(0, v(1).Count - 1)).Where(Function(i) Valor(v(1), i, 0) = item.Id).ToArray()
        For inicio = 0 To linhas.Length - 1 Step 40
            Dim intervalos = linhas.Skip(inicio).Take(40).Select(Function(i)
                Dim num = (i + 1).ToString(CultureInfo.InvariantCulture)
                Return "Profissionais!A" & num & ":J" & num
            End Function).ToArray()
            Dim registros = Await LerAsync(ct, intervalos).ConfigureAwait(False)
            For Each registro In registros
                If Valor(registro, 0, 0) <> item.Id Then Throw New InvalidOperationException("Os vínculos mudaram durante a consulta. Atualize a lista.")
                detalhe.Profissionais.Add(Enumerable.Range(1, 9).Select(Function(j) Valor(registro, 0, j)).ToArray())
            Next
        Next
        Dim previsto As Integer
        If Integer.TryParse(item.Vinculos, previsto) AndAlso previsto <> detalhe.Profissionais.Count Then
            Throw New InvalidOperationException("A quantidade de vínculos não corresponde à solicitação. Atualize a lista e confira a planilha se persistir.")
        End If
        Return detalhe
    End Function
End Class
