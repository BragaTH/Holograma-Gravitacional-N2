using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using HologramaGravitacional.Persistencia;

namespace HologramaGravitacional.WPF.Views
{
    // Painel de consulta dentro da tela de sessão: lista as sessões
    // gravadas no banco e, para a sessão escolhida, as iterações salvas
    // e o estado dos corpos em cada iteração.
    public partial class HistoricoView : UserControl
    {
        // Solicitação para esconder o painel.
        public event EventHandler? FecharSolicitado;

        // NOVO (N2 - BD II): solicitação para repetir uma sessão. Carrega
        // a sessão escolhida (com id, número de iterações e tempo físico),
        // que a tela inicial usa para remontar o universo a partir do
        // banco e simular de novo, fiel à sessão original.
        public event EventHandler<SessaoResumo>? RepetirSessaoSolicitado;

        private RepositorioSessoes? repositorio;
        private long? sessaoAtualId;

        public HistoricoView()
        {
            InitializeComponent();

            // NOVO (N2 - BD II): aba "Consultas rápidas" com os SELECTs
            // prontos de ConsultasPredefinidas.
            ListaConsultas.ItemsSource = ConsultasPredefinidas.Todas;

            ListaConsultas.SelectedIndex = 0;
        }


        // Mostra o painel e carrega as sessões. Se houver uma sessão
        // em andamento, ela já vem selecionada.
        public async Task AbrirAsync(
            RepositorioSessoes repositorio,
            long? sessaoAtualId)
        {
            this.repositorio = repositorio;
            this.sessaoAtualId = sessaoAtualId;

            Visibility = Visibility.Visible;

            await CarregarSessoesAsync(sessaoAtualId);
        }


        private async Task CarregarSessoesAsync(long? selecionarId)
        {
            if (repositorio == null)
            {
                return;
            }

            try
            {
                TextoStatus.Text = "Carregando sessões...";

                IReadOnlyList<SessaoResumo> sessoes =
                    await repositorio.ListarSessoesAsync();

                GradeSessoes.ItemsSource = sessoes;

                TituloSessoes.Text = $"Sessões ({sessoes.Count})";

                SessaoResumo? alvo =
                    sessoes.FirstOrDefault(s => s.Id == selecionarId)
                    ?? sessoes.FirstOrDefault();

                if (alvo != null)
                {
                    GradeSessoes.SelectedItem = alvo;

                    GradeSessoes.ScrollIntoView(alvo);
                }
                else
                {
                    LimparDetalhes();
                }

                TextoStatus.Text =
                    sessoes.Count == 0
                        ? "Nenhuma sessão gravada ainda."
                        : string.Empty;
            }
            catch (Exception erro)
            {
                TextoStatus.Text =
                    "Não foi possível consultar o banco: " +
                    erro.Message;
            }
        }


        private void LimparDetalhes()
        {
            GradeIteracoes.ItemsSource = null;

            GradeCorpos.ItemsSource = null;

            TituloIteracoes.Text = "Iterações salvas";

            TituloCorpos.Text = "Corpos";
        }


        private async void GradeSessoes_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (repositorio == null ||
                GradeSessoes.SelectedItem is not SessaoResumo sessao)
            {
                LimparDetalhes();

                return;
            }

            try
            {
                TextoStatus.Text =
                    $"Carregando iterações da sessão {sessao.Id}...";

                IReadOnlyList<IteracaoResumo> iteracoes =
                    await repositorio.ListarIteracoesAsync(sessao.Id);

                // O usuário pode ter escolhido outra sessão
                // enquanto a consulta estava em andamento.
                if (GradeSessoes.SelectedItem is not SessaoResumo atual ||
                    atual.Id != sessao.Id)
                {
                    return;
                }

                GradeIteracoes.ItemsSource = iteracoes;

                GradeCorpos.ItemsSource = null;

                TituloCorpos.Text = "Corpos";

                TituloIteracoes.Text =
                    $"Iterações salvas da sessão {sessao.Id} " +
                    $"({iteracoes.Count})";

                TextoStatus.Text = string.Empty;

                if (iteracoes.Count > 0)
                {
                    // Seleciona a última iteração gravada,
                    // que mostra o estado mais recente da sessão.
                    GradeIteracoes.SelectedIndex =
                        iteracoes.Count - 1;

                    GradeIteracoes.ScrollIntoView(
                        GradeIteracoes.SelectedItem
                    );
                }
            }
            catch (Exception erro)
            {
                TextoStatus.Text =
                    "Não foi possível consultar as iterações: " +
                    erro.Message;
            }
        }


        private async void GradeIteracoes_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (repositorio == null ||
                GradeIteracoes.SelectedItem is not IteracaoResumo iteracao)
            {
                GradeCorpos.ItemsSource = null;

                TituloCorpos.Text = "Corpos";

                return;
            }

            try
            {
                // ALTERADO (N2 - BD II): a iteração é identificada por
                // (sessão, número); não existe mais o Id da iteração.
                IReadOnlyList<CorpoNaIteracao> corpos =
                    await repositorio.ListarCorposAsync(
                        iteracao.SessaoId,
                        iteracao.Numero);

                if (GradeIteracoes.SelectedItem is not IteracaoResumo atual ||
                    atual.SessaoId != iteracao.SessaoId ||
                    atual.Numero != iteracao.Numero)
                {
                    return;
                }

                GradeCorpos.ItemsSource = corpos;

                TituloCorpos.Text =
                    $"Corpos na iteração {iteracao.Numero} " +
                    $"({corpos.Count})";
            }
            catch (Exception erro)
            {
                TextoStatus.Text =
                    "Não foi possível consultar os corpos: " +
                    erro.Message;
            }
        }


        private async void Atualizar_Click(
            object sender,
            RoutedEventArgs e)
        {
            // Mantém a sessão escolhida; se não houver, usa a atual.
            long? selecionada =
                (GradeSessoes.SelectedItem as SessaoResumo)?.Id
                ?? sessaoAtualId;

            await CarregarSessoesAsync(selecionada);
        }


        // =========================================================
        // CONSULTAS RÁPIDAS (NOVO - N2 - BD II)
        // =========================================================

        private void ListaConsultas_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (ListaConsultas.SelectedItem is not ConsultaPredefinida consulta)
            {
                return;
            }

            TextoDescricaoConsulta.Text = consulta.Descricao;

            // O número do corpo só é pedido pela consulta de trajetória.
            PainelCorpo.Visibility =
                consulta.UsaCorpo
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }


        private async void ExecutarConsulta_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (repositorio == null ||
                ListaConsultas.SelectedItem is not ConsultaPredefinida consulta)
            {
                return;
            }

            long sessaoId = 0;

            if (consulta.UsaSessao)
            {
                // A sessão é a escolhida na aba "Sessões e iterações".
                if (GradeSessoes.SelectedItem is not SessaoResumo sessao)
                {
                    TextoStatus.Text =
                        "Escolha uma sessão na aba \"Sessões e iterações\" " +
                        "antes de executar esta consulta.";

                    return;
                }

                sessaoId = sessao.Id;
            }

            int corpoNumero = 1;

            if (consulta.UsaCorpo &&
                (!int.TryParse(CaixaCorpo.Text.Trim(), out corpoNumero) ||
                 corpoNumero < 1))
            {
                TextoStatus.Text =
                    "Informe o número do corpo (inteiro a partir de 1).";

                return;
            }

            BotaoExecutarConsulta.IsEnabled = false;

            try
            {
                TextoStatus.Text = "Executando consulta...";

                DataTable tabela =
                    await repositorio.ExecutarConsultaAsync(
                        consulta,
                        sessaoId,
                        corpoNumero);

                GradeConsulta.ItemsSource = tabela.DefaultView;

                TextoStatus.Text =
                    tabela.Rows.Count == 0
                        ? "A consulta não retornou linhas."
                        : $"{tabela.Rows.Count} linha(s).";
            }
            catch (Exception erro)
            {
                TextoStatus.Text =
                    "Não foi possível executar a consulta: " +
                    erro.Message;
            }
            finally
            {
                BotaoExecutarConsulta.IsEnabled = true;
            }
        }


        // Os nomes das colunas vêm do SELECT (por exemplo, "energia_inicial").
        // O WPF trata "_" no cabeçalho como tecla de atalho e o esconde,
        // então o "_" é trocado por espaço.
        private void GradeConsulta_AutoGeneratingColumn(
            object? sender,
            DataGridAutoGeneratingColumnEventArgs e)
        {
            e.Column.Header =
                e.PropertyName.Replace('_', ' ');
        }


        private void Fechar_Click(
            object sender,
            RoutedEventArgs e)
        {
            FecharSolicitado?.Invoke(
                this,
                EventArgs.Empty
            );
        }

        // NOVO (N2 - BD II): pede para repetir a sessão selecionada.
        private void Repetir_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (GradeSessoes.SelectedItem is not SessaoResumo sessao)
            {
                TextoStatus.Text =
                    "Escolha uma sessão na lista para repetir.";

                return;
            }

            RepetirSessaoSolicitado?.Invoke(this, sessao);
        }
    }
}
