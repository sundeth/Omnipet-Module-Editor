// OmnipetModuleEditor/Controls/PetListPanel.cs
using System.Drawing;
using System.Windows.Forms;
using OmnipetModuleEditor.Utils;

namespace OmnipetModuleEditor.Controls
{
    /// <summary>
    /// Panel that displays a list of pets and provides Add, Remove, Copy, and Paste buttons.
    /// </summary>
    public class PetListPanel : UserControl
    {
        /// <summary>
        /// Panel that contains the list of pet panels.
        /// </summary>
        public Panel PanelPetList { get; private set; }

        /// <summary>
        /// Button to add a new pet.
        /// </summary>
        public Button BtnAdd { get; private set; }

        /// <summary>
        /// Button to remove the selected pet.
        /// </summary>
        public Button BtnRemove { get; private set; }

        /// <summary>
        /// Button to copy the selected pet.
        /// </summary>
        public Button BtnCopy { get; private set; }

        /// <summary>
        /// Button to paste a copied pet.
        /// </summary>
        public Button BtnPaste { get; private set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="PetListPanel"/> class.
        /// </summary>
        public PetListPanel()
        {
            InitializeComponent();
        }

        #region Initialization

        /// <summary>
        /// Initializes the layout and child controls.
        /// </summary>
        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;

            var leftLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = SystemColors.ControlLight
            };
            leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Panel for the pet list
            PanelPetList = new Panel
            {
                Name = "PanelPetList",
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.White
            };
            leftLayout.Controls.Add(PanelPetList, 0, 0);

            // Add button
            BtnAdd = new Button
            {
                Text = Properties.Resources.Button_Add ?? "Add"
            };

            // Remove button
            BtnRemove = new Button
            {
                Text = Properties.Resources.Button_Remove ?? "Remove"
            };

            // Copy button
            BtnCopy = new Button
            {
                Text = Properties.Resources.Button_Copy ?? "Copy"
            };

            // Paste button
            BtnPaste = new Button
            {
                Text = Properties.Resources.Button_Paste ?? "Paste"
            };

            // Under the list, wrapping in a narrow column (LayoutStandards).
            leftLayout.Controls.Add(LayoutStandards.ListButtonRow(PanelPetList, BtnAdd, BtnRemove, BtnCopy, BtnPaste), 0, 1);

            this.Controls.Add(leftLayout);
        }

        #endregion
    }
}