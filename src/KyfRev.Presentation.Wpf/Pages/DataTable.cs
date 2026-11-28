using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Ce qu'est une case d'un <see cref="DataTable"/>.</summary>
public enum DataCellKind
{
    /// <summary>Une case de données.</summary>
    Data,

    /// <summary>L'en-tête d'une colonne.</summary>
    ColumnHeader,

    /// <summary>L'en-tête d'une ligne : la première case, qui la nomme.</summary>
    RowHeader,
}

/// <summary>
/// Un vrai tableau pour le lecteur d'écran (rangée 32A) : ses cases (<see cref="DataCell"/>), où qu'elles soient dans sa
/// mise en page, se lisent une à une avec l'en-tête de leur ligne et celui de leur colonne (Ctrl+Alt et les flèches dans le
/// Narrateur).
/// </summary>
internal sealed class DataTable : ContentControl
{
    static DataTable()
    {
        FocusableProperty.OverrideMetadata(typeof(DataTable), new FrameworkPropertyMetadata(false));
        IsTabStopProperty.OverrideMetadata(typeof(DataTable), new FrameworkPropertyMetadata(false));
    }

    /// <summary>Ses cases, dans l'ordre de l'arbre visuel.</summary>
    internal IEnumerable<DataCell> Cells() => Descendants(this);

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new DataTablePeer(this);

    private static IEnumerable<DataCell> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is DataCell cell)
            {
                if (cell.IsVisible)
                {
                    yield return cell;
                }
                continue;
            }
            foreach (var nested in Descendants(child))
            {
                yield return nested;
            }
        }
    }

    /// <summary>Le tableau, avec ses motifs Grille et Tableau.</summary>
    internal sealed class DataTablePeer(DataTable owner) : FrameworkElementAutomationPeer(owner), IGridProvider, ITableProvider
    {
        private DataTable Table => (DataTable)Owner;

        /// <inheritdoc/>
        public int RowCount => Table.Cells().Where(cell => cell.Kind != DataCellKind.ColumnHeader).Select(cell => cell.Row).DefaultIfEmpty(-1).Max() + 1;

        /// <inheritdoc/>
        public int ColumnCount => Table.Cells().Select(cell => cell.Column).DefaultIfEmpty(-1).Max() + 1;

        /// <inheritdoc/>
        public RowOrColumnMajor RowOrColumnMajor => RowOrColumnMajor.RowMajor;

        /// <inheritdoc/>
        public IRawElementProviderSimple? GetItem(int row, int column) => CellAt(row, column) is { } found ? Provider(found) : null;

        /// <inheritdoc/>
        public IRawElementProviderSimple[] GetColumnHeaders() => [.. ColumnHeaders().Select(Provider).OfType<IRawElementProviderSimple>()];

        /// <inheritdoc/>
        public IRawElementProviderSimple[] GetRowHeaders() => [.. RowHeaders().Select(Provider).OfType<IRawElementProviderSimple>()];

        /// <summary>La case d'une ligne et d'une colonne, en-têtes de colonnes exclus ; rien hors du tableau.</summary>
        internal DataCell? CellAt(int row, int column) =>
            Table.Cells().FirstOrDefault(cell => cell.Kind != DataCellKind.ColumnHeader && cell.Row == row && cell.Column == column);

        /// <summary>Les en-têtes de colonnes.</summary>
        internal IEnumerable<DataCell> ColumnHeaders() => Table.Cells().Where(cell => cell.Kind == DataCellKind.ColumnHeader);

        /// <summary>Les en-têtes de lignes.</summary>
        internal IEnumerable<DataCell> RowHeaders() => Table.Cells().Where(cell => cell.Kind == DataCellKind.RowHeader);

        /// <inheritdoc/>
        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface is PatternInterface.Grid or PatternInterface.Table ? this : base.GetPattern(patternInterface);

        /// <inheritdoc/>
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Table;

        /// <inheritdoc/>
        protected override string GetClassNameCore() => nameof(DataTable);

        internal IRawElementProviderSimple? Provider(DataCell cell) =>
            UIElementAutomationPeer.CreatePeerForElement(cell) is { } peer ? ProviderFromPeer(peer) : null;
    }
}

/// <summary>Une case d'un <see cref="DataTable"/> : sa ligne, sa colonne, et si elle est un en-tête.</summary>
internal sealed class DataCell : ContentControl
{
    /// <summary>Propriété <see cref="Row"/>.</summary>
    public static readonly DependencyProperty RowProperty = DependencyProperty.Register(nameof(Row), typeof(int), typeof(DataCell), new PropertyMetadata(0));

    /// <summary>Propriété <see cref="Column"/>.</summary>
    public static readonly DependencyProperty ColumnProperty = DependencyProperty.Register(nameof(Column), typeof(int), typeof(DataCell), new PropertyMetadata(0));

    /// <summary>Propriété <see cref="Kind"/>.</summary>
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(DataCellKind), typeof(DataCell), new PropertyMetadata(DataCellKind.Data));

    static DataCell()
    {
        FocusableProperty.OverrideMetadata(typeof(DataCell), new FrameworkPropertyMetadata(false));
        IsTabStopProperty.OverrideMetadata(typeof(DataCell), new FrameworkPropertyMetadata(false));
    }

    /// <summary>Sa ligne, à partir de 0 ; un en-tête de colonne n'en a pas.</summary>
    public int Row
    {
        get => (int)GetValue(RowProperty);
        set => SetValue(RowProperty, value);
    }

    /// <summary>Sa colonne, à partir de 0.</summary>
    public int Column
    {
        get => (int)GetValue(ColumnProperty);
        set => SetValue(ColumnProperty, value);
    }

    /// <summary>Une case de données, ou un en-tête.</summary>
    public DataCellKind Kind
    {
        get => (DataCellKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new DataCellPeer(this);

    /// <summary>Une case, avec ses motifs Élément de grille et Élément de tableau.</summary>
    internal sealed class DataCellPeer(DataCell owner) : FrameworkElementAutomationPeer(owner), IGridItemProvider, ITableItemProvider
    {
        private DataCell Cell => (DataCell)Owner;

        /// <inheritdoc/>
        public int Row => Cell.Row;

        /// <inheritdoc/>
        public int Column => Cell.Column;

        /// <inheritdoc/>
        public int RowSpan => 1;

        /// <inheritdoc/>
        public int ColumnSpan => 1;

        /// <inheritdoc/>
        public IRawElementProviderSimple? ContainingGrid => Table() is { } table && CreatePeerForElement(table) is { } peer ? ProviderFromPeer(peer) : null;

        /// <inheritdoc/>
        public IRawElementProviderSimple[] GetColumnHeaderItems() => Wrap(ColumnHeaderCells());

        /// <inheritdoc/>
        public IRawElementProviderSimple[] GetRowHeaderItems() => Wrap(RowHeaderCells());

        /// <summary>L'en-tête de sa colonne.</summary>
        internal IEnumerable<DataCell> ColumnHeaderCells() => InTable(cell => cell.Kind == DataCellKind.ColumnHeader && cell.Column == Cell.Column);

        /// <summary>L'en-tête de sa ligne ; aucun pour un en-tête de colonne, ni pour l'en-tête de ligne lui-même.</summary>
        internal IEnumerable<DataCell> RowHeaderCells() =>
            Cell.Kind == DataCellKind.ColumnHeader ? [] : InTable(cell => cell.Kind == DataCellKind.RowHeader && cell.Row == Cell.Row && !ReferenceEquals(cell, Cell));

        /// <inheritdoc/>
        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface is PatternInterface.GridItem or PatternInterface.TableItem ? this : base.GetPattern(patternInterface);

        /// <inheritdoc/>
        protected override AutomationControlType GetAutomationControlTypeCore() =>
            Cell.Kind == DataCellKind.Data ? AutomationControlType.DataItem : AutomationControlType.HeaderItem;

        /// <inheritdoc/>
        protected override string GetClassNameCore() => nameof(DataCell);

        /// <inheritdoc/>
        protected override string GetNameCore() =>
            AutomationProperties.GetName(Cell) is { Length: > 0 } name ? name : Cell.Content as string ?? string.Empty;

        /// <inheritdoc/>
        protected override List<AutomationPeer>? GetChildrenCore() => null;

        internal DataTable? Table()
        {
            DependencyObject? parent = Cell;
            while (parent is not null and not DataTable)
            {
                parent = VisualTreeHelper.GetParent(parent);
            }
            return parent as DataTable;
        }

        private IEnumerable<DataCell> InTable(Func<DataCell, bool> match) => Table() is { } table ? table.Cells().Where(match) : [];

        private IRawElementProviderSimple[] Wrap(IEnumerable<DataCell> cells) =>
            [.. cells.Select(cell => CreatePeerForElement(cell)).OfType<AutomationPeer>().Select(ProviderFromPeer).OfType<IRawElementProviderSimple>()];
    }
}

/// <summary>Les lignes d'un tableau : leur liste n'a rien à dire au lecteur d'écran, ses cases parlent.</summary>
internal sealed class DataRows : ItemsControl
{
    static DataRows()
    {
        FocusableProperty.OverrideMetadata(typeof(DataRows), new FrameworkPropertyMetadata(false));
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new DataRowsPeer(this);

    private sealed class DataRowsPeer(DataRows owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override bool IsControlElementCore() => false;

        protected override bool IsContentElementCore() => false;
    }
}
