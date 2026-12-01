Public Class FormSystemStart

    Private Async Sub FormSystemStart_Shown(sender As Object, e As EventArgs) Handles MyBase.Shown
        Dim versaoAtual As Version = AtualizacaoPacote.VersaoDoExecutavel(Application.ExecutablePath)
        Text = $"{Text} - v{versaoAtual}"

        If Environment.GetCommandLineArgs().Contains(AtualizacaoPacote.ArgumentoReabertura, StringComparer.Ordinal) Then Return

        Dim instalacao As String = Application.StartupPath
        Dim atualizador As String = IO.Path.Combine(instalacao, AtualizacaoPacote.NomeAtualizador)
        Dim servidor As String = If(My.Settings.server, String.Empty).Trim()
        If String.IsNullOrWhiteSpace(servidor) Then
            servidor = If(My.Settings.serverAME, String.Empty).Trim()
        End If

        If String.IsNullOrWhiteSpace(servidor) OrElse
            Not IO.File.Exists(atualizador) OrElse
            Not IO.File.Exists(IO.Path.Combine(instalacao, AtualizacaoPacote.NomeCertificado)) Then Return

        Dim origem As String = $"\\{servidor}\Gerenciador\Atualizacoes\Secretaria"
        Dim manifesto As AtualizacaoPacote.Manifesto
        Dim versaoNova As Version
        Try
            manifesto = Await Threading.Tasks.Task.Run(Function() AtualizacaoPacote.LerManifesto(IO.Path.Combine(origem, AtualizacaoPacote.NomeManifesto)))
            versaoNova = manifesto.ObterVersao()
        Catch ex As Exception
            Trace.TraceInformation("Consulta de atualização do Secretaria: " & ex.Message)
            Return
        End Try

        If IsDisposed OrElse Not Visible OrElse versaoNova.CompareTo(versaoAtual) <= 0 Then Return

        Dim resposta = MessageBox.Show(Me,
            $"A versão {versaoNova} do Secretaria está disponível. Deseja atualizar agora? O aplicativo será reaberto após a instalação.",
            "Atualização do Secretaria", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
        If resposta <> DialogResult.Yes Then Return

        Dim id As Guid = Guid.NewGuid()
        Dim atualizadorIniciado As Boolean = False
        Enabled = False
        UseWaitCursor = True
        Try
            Await Threading.Tasks.Task.Run(Sub() AtualizacaoPacote.Preparar(instalacao, origem, id, manifesto))
            If IsDisposed Then Return

            Using atual = Process.GetCurrentProcess()
                Using processo = Process.Start(New ProcessStartInfo(atualizador, $"{atual.Id} {id:N}") With {
                    .WorkingDirectory = instalacao,
                    .UseShellExecute = False
                })
                    If processo Is Nothing Then Throw New IO.IOException("O Windows não iniciou o atualizador.")
                    atualizadorIniciado = True
                End Using
            End Using
            Close()
        Catch ex As Exception
            If Not IsDisposed Then
                MessageBox.Show(Me, "Não foi possível iniciar a atualização." & vbCrLf & ex.Message,
                    "Atualização do Secretaria", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            End If
        Finally
            If Not atualizadorIniciado Then AtualizacaoPacote.LimparPreparacao(AtualizacaoPacote.PastaPreparacao(instalacao, id))
            If Not IsDisposed Then
                UseWaitCursor = False
                Enabled = True
            End If
        End Try
    End Sub

    Private Sub btOuvidoria_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btOuvidoria.Click
        FormLogin.Show()
        FormLogin.system = "EOUVE"
        Me.Visible = False
    End Sub

    Private Sub btRecepcao_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles btRecepcao.Click
        FormLogin.Show()
        FormLogin.system = "EMTU"
        Me.Visible = False
    End Sub

    Private Sub btCNES_Click_1(sender As Object, e As EventArgs) Handles btCNES.Click
        FormLogin.Show()
        FormLogin.system = "CNES"
        Me.Visible = False
    End Sub
    Private Sub btSair_Click(sender As Object, e As EventArgs) Handles btSair.Click
        Me.Close()
    End Sub

    Private Sub UsuárioToolStripMenuItem_Click(sender As Object, e As EventArgs) Handles UsuárioToolStripMenuItem.Click
        FormLogin.Show()
        FormLogin.system = "CADUSUARIOS"
        Me.Visible = False
    End Sub
    Private Sub btBLH_Click(sender As Object, e As EventArgs) Handles btBLH.Click
        FormBLHmain.Show()
        Me.Visible = False
    End Sub
    Private Sub btAME_Click(sender As Object, e As EventArgs) Handles btAME.Click
        FormLogin.system = "AME"
        If My.Settings.databaseAME = "" Then
            MessageBox.Show("Configuração do banco de dados AME não encontrada. Por favor, configure o banco de dados nas configurações do sistema.", "Configuração ausente", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            FormAMEbd.ShowDialog()
        End If
        FormLogin.Show()
        Me.Visible = False
    End Sub

    Private Sub MenuStrip1_ItemClicked(sender As Object, e As ToolStripItemClickedEventArgs) Handles MenuStrip1.ItemClicked

    End Sub
End Class
