using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OmnipetModuleEditor.OmniNet
{
    /// <summary>
    /// Form for publishing, unpublishing, or managing a module on OmniNet.
    /// </summary>
    public class PublishModuleForm : Form
    {
        private readonly string _modulePath;
        private readonly string _moduleName;
        private readonly string _moduleVersion;

        private Label lblInfo;
        private Label lblModuleStatus;
        private Label lblStatus;
        private Label lblVersions; // which players get this version (Omninet 1.1)
        private Label lblError;
        private Button btnPublish;
        private Button btnUnpublish;
        private Button btnManageContributors;
        private Button btnCancel;
        private ProgressBar progressBar;
        
        private string _action; // "create_new", "update_existing", "not_authorized"
        private string _moduleId; // Module ID from check response
        private bool _isOwner; // True if user is the owner (not just contributor)
        private string _currentStatus; // Current module status: "published", "unpublished", "banned"

        public PublishModuleForm(string modulePath, string moduleName, string moduleVersion)
        {
            _modulePath = modulePath;
            _moduleName = moduleName;
            _moduleVersion = moduleVersion;

            InitializeComponent();
            CheckModuleStatus();
        }

        private void InitializeComponent()
        {
            this.Text = "Manage Module";
            this.Size = new Size(500, 450);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 8,
                Padding = new Padding(20)
            };

            // Module info
            lblInfo = new Label
            {
                Text = $"Module: {_moduleName}\nVersion: {_moduleVersion}",
                Dock = DockStyle.Fill,
                AutoSize = false,
                Height = 50,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 10, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            layout.Controls.Add(lblInfo, 0, 0);

            // Module status label (new)
            lblModuleStatus = new Label
            {
                Text = "",
                Dock = DockStyle.Fill,
                AutoSize = false,
                Height = 30,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 9, FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false
            };
            layout.Controls.Add(lblModuleStatus, 0, 1);

            // Status
            lblStatus = new Label
            {
                Text = "Checking module status...",
                Dock = DockStyle.Fill,
                AutoSize = false,
                Height = 60,
                TextAlign = ContentAlignment.MiddleCenter
            };
            layout.Controls.Add(lblStatus, 0, 2);

            // Which players get the version (check-publish's min_game_version,
            // server_floor and legacy_version); empty for a server from before.
            lblVersions = new Label
            {
                Text = "",
                Dock = DockStyle.Fill,
                AutoSize = false,
                Height = 45,
                TextAlign = ContentAlignment.MiddleCenter
            };
            layout.Controls.Add(lblVersions, 0, 3);

            // Error label
            lblError = new Label
            {
                Text = "",
                Dock = DockStyle.Fill,
                ForeColor = Color.Red,
                TextAlign = ContentAlignment.MiddleCenter,
                Height = 40
            };
            layout.Controls.Add(lblError, 0, 4);

            // Progress bar
            progressBar = new ProgressBar
            {
                Dock = DockStyle.Fill,
                Style = ProgressBarStyle.Marquee,
                Visible = true,
                Height = 15
            };
            layout.Controls.Add(progressBar, 0, 5);

            // Buttons panel - horizontal layout
            var buttonPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, 10, 0, 0),
                WrapContents = true
            };

            btnPublish = new Button
            {
                Text = "Publish",
                Width = 120,
                Height = 35,
                Enabled = false
            };
            btnPublish.Click += BtnPublish_Click;
            buttonPanel.Controls.Add(btnPublish);

            btnUnpublish = new Button
            {
                Text = "Unpublish",
                Width = 120,
                Height = 35,
                Enabled = false,
                Visible = false
            };
            btnUnpublish.Click += BtnUnpublish_Click;
            buttonPanel.Controls.Add(btnUnpublish);

            btnManageContributors = new Button
            {
                Text = "Contributors",
                Width = 120,
                Height = 35,
                Enabled = false,
                Visible = false
            };
            btnManageContributors.Click += BtnManageContributors_Click;
            buttonPanel.Controls.Add(btnManageContributors);

            btnCancel = new Button
            {
                Text = "Close",
                Width = 80,
                Height = 35,
                DialogResult = DialogResult.Cancel
            };
            buttonPanel.Controls.Add(btnCancel);

            layout.Controls.Add(buttonPanel, 0, 6);

            this.Controls.Add(layout);
            this.CancelButton = btnCancel;
        }

        private async void CheckModuleStatus()
        {
            var config = OmniNetConfig.Instance;

            if (!config.IsLoggedIn)
            {
                lblStatus.Text = "You must be logged in to manage modules.";
                lblStatus.ForeColor = Color.Red;
                progressBar.Visible = false;
                return;
            }

            try
            {
                using (var client = new OmniNetApiClient())
                {
                    var content = OmnipetModuleEditor.Utils.GameVersion.Content.Read(_modulePath);
                    string declared = content.DeclaredMinimum;
                    var response = await client.CheckModuleAsync(_moduleName, _moduleVersion, config.SecretKey, declared,
                                                                 content.BattleFormat);

                    if (response.Success && response.Data != null)
                    {
                        ShowVersions(response.Data, declared);

                        // Store module ID from response (use existing_module_id or module_id)
                        _moduleId = response.Data.module_id ?? response.Data.existing_module_id;
                        _action = response.Data.action;

                        System.Diagnostics.Debug.WriteLine($"[PublishModuleForm] Check response: action={_action}, module_id={_moduleId}");

                        // If module exists, get detailed status
                        if (_action == "update_existing" && !string.IsNullOrEmpty(_moduleId))
                        {
                            await LoadModuleDetails();
                        }

                        switch (_action)
                        {
                            case "create_new":
                                lblStatus.Text = "This module name is available.\nClick Publish to create a new module.";
                                lblStatus.ForeColor = Color.Green;
                                btnPublish.Enabled = true;
                                btnPublish.Text = "Publish New";
                                break;

                            case "update_existing":
                                // Status message will be updated by LoadModuleDetails
                                lblStatus.ForeColor = Color.Blue;
                                btnPublish.Enabled = true;
                                btnPublish.Text = "Update Module";
                                
                                // Show additional buttons for existing modules
                                btnUnpublish.Visible = true;
                                btnUnpublish.Enabled = true;
                                btnManageContributors.Visible = true;
                                btnManageContributors.Enabled = true;
                                
                                _isOwner = true; // User can update, so they're owner or contributor
                                break;

                            case "name_taken":
                                lblStatus.Text = "This module name is already taken by another user.\nPlease choose a different name in module.json.";
                                lblStatus.ForeColor = Color.Red;
                                break;

                            case "not_authorized":
                                lblStatus.Text = response.Data.message ?? 
                                    "You are not the owner or a contributor of this module.\nContact the owner to be added as a contributor.";
                                lblStatus.ForeColor = Color.Red;
                                break;

                            default:
                                lblStatus.Text = response.Data.message ?? "Unknown status.";
                                break;
                        }
                    }
                    else
                    {
                        lblStatus.Text = response.ErrorMessage ?? "Failed to check module status.";
                        lblStatus.ForeColor = Color.Red;
                    }
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = $"Error: {ex.Message}";
                lblStatus.ForeColor = Color.Red;
                System.Diagnostics.Debug.WriteLine($"[PublishModuleForm] Check error: {ex}");
            }
            finally
            {
                progressBar.Visible = false;
            }
        }

        /// <summary>
        /// Which players get the version being published, from check-publish's
        /// min_game_version, server_floor and legacy_version (Omninet 1.1):
        /// "Players on Omnipet 1.0 keep DMC 1.0.4; players on 1.1.0 and later
        /// get 1.0.5." A server from before sends none of them: nothing shown.
        /// </summary>
        private void ShowVersions(CheckModuleResponse check, string declared)
        {
            lblVersions.Text = "";
            lblVersions.ForeColor = SystemColors.ControlText;
            if (check == null || !check.has_version_fields)
                return;

            // What the zip will declare; the server's reading of it otherwise.
            string minimum = !OmnipetModuleEditor.Utils.GameVersion.IsBlank(declared) ? declared.Trim() : check.min_game_version;
            string floor = check.server_floor;
            bool noMinimum = OmnipetModuleEditor.Utils.GameVersion.IsBlank(minimum);

            if (!noMinimum && OmnipetModuleEditor.Utils.GameVersion.Parse(minimum) == null)
            {
                lblVersions.Text = $"Requires Omnipet \"{minimum}\" is not a version: write it as "
                    + $"{OmnipetModuleEditor.Utils.GameVersion.EditorGameVersion} on the Module tab.";
                lblVersions.ForeColor = Color.Red;
                return;
            }

            if (!OmnipetModuleEditor.Utils.GameVersion.IsBlank(floor)
                && (noMinimum || (OmnipetModuleEditor.Utils.GameVersion.Compare(minimum, floor) ?? -1) < 0))
            {
                lblVersions.Text = $"Omninet refuses this version: its content needs Omnipet {floor}, but it requires "
                    + (noMinimum ? "none" : minimum) + ". Set Requires Omnipet on the Module tab.";
                lblVersions.ForeColor = Color.Red;
                return;
            }

            // A minimum the 1.0 games meet (or none) reaches every player.
            if (noMinimum || OmnipetModuleEditor.Utils.GameVersion.Satisfies(
                    OmnipetModuleEditor.Utils.GameVersion.LegacyClientVersion, minimum))
            {
                lblVersions.Text = $"Every player gets {_moduleName} {_moduleVersion}, Omnipet 1.0 included.";
                return;
            }

            lblVersions.Text = string.IsNullOrWhiteSpace(check.legacy_version)
                ? $"Players on Omnipet 1.0 do not see {_moduleName}: it has no version for them. Players on {minimum} and later get {_moduleVersion}."
                : $"Players on Omnipet 1.0 keep {_moduleName} {check.legacy_version}; players on {minimum} and later get {_moduleVersion}.";
        }

        private async Task LoadModuleDetails()
        {
            try
            {
                var config = OmniNetConfig.Instance;
                using (var client = new OmniNetApiClient())
                {
                    var response = await client.GetModuleStatusAsync(_moduleId, config.SecretKey);

                    if (response.Success && response.Data != null && response.Data.success)
                    {
                        _currentStatus = response.Data.status ?? "unknown";
                        
                        System.Diagnostics.Debug.WriteLine($"[PublishModuleForm] Module status: {_currentStatus}");

                        // Update status label with color coding
                        lblModuleStatus.Visible = true;
                        
                        switch (_currentStatus.ToLower())
                        {
                            case "published":
                                lblModuleStatus.Text = "Status: PUBLISHED ?";
                                lblModuleStatus.ForeColor = Color.Green;
                                lblStatus.Text = "Module is currently published.\nClick Update to publish a new version, or use options below.";
                                btnUnpublish.Text = "Unpublish";
                                break;
                            
                            case "unpublished":
                                lblModuleStatus.Text = "Status: UNPUBLISHED";
                                lblModuleStatus.ForeColor = Color.Orange;
                                lblStatus.Text = "Module is unpublished (not visible to users).\nClick Publish to make it available again.";
                                btnPublish.Text = "Publish";
                                btnUnpublish.Visible = false; // Already unpublished
                                break;
                            
                            case "banned":
                                lblModuleStatus.Text = "Status: BANNED ?";
                                lblModuleStatus.ForeColor = Color.Red;
                                lblStatus.Text = "This module has been banned by administrators.\nContact support for more information.";
                                lblStatus.ForeColor = Color.Red;
                                btnPublish.Enabled = false;
                                btnUnpublish.Enabled = false;
                                break;
                            
                            default:
                                lblModuleStatus.Text = $"Status: {_currentStatus.ToUpper()}";
                                lblModuleStatus.ForeColor = Color.Gray;
                                lblStatus.Text = "You own this module.\nClick Publish to update, or use other options below.";
                                break;
                        }
                    }
                    else
                    {
                        // Failed to get detailed status, use default message
                        lblStatus.Text = "You own this module.\nClick Publish to update, or use other options below.";
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PublishModuleForm] LoadModuleDetails error: {ex}");
                // Don't show error to user, just use default message
                lblStatus.Text = "You own this module.\nClick Publish to update, or use other options below.";
            }
        }

        private async void BtnPublish_Click(object sender, EventArgs e)
        {
            // Block publishing of incomplete modules before any upload happens.
            var validationErrors = ValidateModuleForPublish();
            if (validationErrors.Count > 0)
            {
                MessageBox.Show(
                    "This module cannot be published until the following issues are resolved:\n\n• "
                    + string.Join("\n• ", validationErrors),
                    "Cannot Publish Module",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            var confirmMessage = _action == "create_new"
                ? "Are you sure you want to publish this new module to OmniNet?"
                : "Are you sure you want to update this module on OmniNet?";

            var result = MessageBox.Show(confirmMessage, "Confirm Publish",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (result != DialogResult.Yes)
                return;

            SetLoading(true);
            lblError.Text = "";

            try
            {
                var config = OmniNetConfig.Instance;
                using (var client = new OmniNetApiClient())
                {
                    var response = await client.PublishModuleAsync(config.SecretKey, _modulePath);

                    if (response.Success && response.Data != null)
                    {
                        // Store the module ID from publish response
                        _moduleId = response.Data.module_id ?? _moduleId;
                        var version = response.Data.version ?? _moduleVersion;
                        
                        MessageBox.Show(
                            $"Module published successfully!\n\nModule ID: {_moduleId}\nVersion: {version}",
                            "Success",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);

                        // Refresh status to show new options
                        CheckModuleStatus();
                    }
                    else
                    {
                        lblError.Text = response.ErrorMessage ?? response.Data?.message ?? "Failed to publish module.";
                    }
                }
            }
            catch (Exception ex)
            {
                lblError.Text = $"Error: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"[PublishModuleForm] Publish error: {ex}");
            }
            finally
            {
                SetLoading(false);
            }
        }

        private async void BtnUnpublish_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_moduleId))
            {
                MessageBox.Show("Module ID is not available. Cannot unpublish.", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var result = MessageBox.Show(
                "Are you sure you want to unpublish this module?\n\nIt will no longer be available for download.",
                "Confirm Unpublish",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (result != DialogResult.Yes)
                return;

            SetLoading(true);
            lblError.Text = "";

            try
            {
                var config = OmniNetConfig.Instance;
                using (var client = new OmniNetApiClient())
                {
                    var response = await client.UnpublishModuleAsync(_moduleId, config.SecretKey);

                    if (response.Success && response.Data != null && response.Data.success)
                    {
                        MessageBox.Show("Module unpublished successfully.", "Success",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        
                        this.DialogResult = DialogResult.OK;
                        this.Close();
                    }
                    else
                    {
                        lblError.Text = response.ErrorMessage ?? response.Data?.message ?? "Failed to unpublish module.";
                    }
                }
            }
            catch (Exception ex)
            {
                lblError.Text = $"Error: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"[PublishModuleForm] Unpublish error: {ex}");
            }
            finally
            {
                SetLoading(false);
            }
        }

        private void BtnManageContributors_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_moduleId))
            {
                MessageBox.Show("Module ID is not available. Cannot manage contributors.", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                using (var form = new ManageContributorsForm(_moduleId, _moduleName))
                {
                    form.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error opening contributors form: {ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                System.Diagnostics.Debug.WriteLine($"[PublishModuleForm] Contributors error: {ex}");
            }
        }

        /// <summary>
        /// Validate that the module on disk meets the minimum requirements to
        /// be published. Returns a list of human-readable problems (empty = OK).
        ///
        /// Rules:
        ///   - logo.png must always exist (Flag.png is retired, 2026-12-15:
        ///     the game no longer reads it).
        ///   - A journey without an icon of its own needs BattleIcon.png.
        ///   - At least one pet (monster.json).
        ///   - Every adventure journey needs at least one pet to fight (battle.json).
        ///   - Requires Omnipet (min_game_version) can be read and is not below
        ///     what the content needs (utils/GameVersion.cs; the report's error):
        ///     Omninet checks only journeys, so a 1.0 game would otherwise get
        ///     a module it cannot run.
        /// </summary>
        private List<string> ValidateModuleForPublish()
        {
            var errors = new List<string>();

            if (string.IsNullOrEmpty(_modulePath) || !Directory.Exists(_modulePath))
            {
                errors.Add("Module folder could not be found.");
                return errors;
            }

            // The logo is always required.
            if (!File.Exists(Path.Combine(_modulePath, "logo.png")))
                errors.Add("Missing logo sprite (logo.png).");

            var journeys = OmnipetModuleEditor.Utils.JourneyData.Load(_modulePath, null).File.Journeys;

            // The battle icon is the button of a journey without an icon.
            if (journeys.Any(j => string.IsNullOrEmpty(j.Icon)) && !File.Exists(Path.Combine(_modulePath, "BattleIcon.png")))
                errors.Add("A journey without an icon of its own requires a battle icon (BattleIcon.png).");

            // At least one pet.
            if (CountPets() < 1)
                errors.Add("Module must have at least one pet.");

            // An adventure needs something to fight.
            foreach (var journey in journeys.Where(j => j.Type == OmnipetModuleEditor.Models.Journey.Adventure))
                if (!journey.Areas.SelectMany(a => a.Rounds).Any(r => r.Pets.Count > 0))
                    errors.Add($"The adventure journey \"{journey.Name}\" ({journey.Id}) has no pets to fight.");

            // The lowest game it asks for against what its content needs.
            var content = OmnipetModuleEditor.Utils.GameVersion.Content.Read(_modulePath);
            var floor = OmnipetModuleEditor.Utils.GameVersion.FloorOf(content);
            switch (OmnipetModuleEditor.Utils.GameVersion.Judge(content.DeclaredMinimum, floor))
            {
                case OmnipetModuleEditor.Utils.GameVersion.Standing.Unreadable:
                    errors.Add($"Requires Omnipet \"{content.DeclaredMinimum.Trim()}\" is not a version: write it as "
                        + $"{OmnipetModuleEditor.Utils.GameVersion.EditorGameVersion} (Module tab).");
                    break;
                case OmnipetModuleEditor.Utils.GameVersion.Standing.BelowFloor:
                    errors.Add($"Its content needs Omnipet {floor.Version} ({string.Join(", ", floor.Reasons)}): "
                        + $"set Requires Omnipet to {floor.Version}"
                        + (OmnipetModuleEditor.Utils.GameVersion.IsBlank(content.DeclaredMinimum) ? "" : " or later")
                        + " on the Module tab.");
                    break;
            }

            return errors;
        }

        /// <summary>Counts pets in monster.json (0 on any error).</summary>
        private int CountPets()
        {
            try
            {
                string monsterPath = Path.Combine(_modulePath, "monster.json");
                if (!File.Exists(monsterPath))
                    return 0;
                using (var doc = JsonDocument.Parse(File.ReadAllText(monsterPath)))
                {
                    if (doc.RootElement.TryGetProperty("monster", out var arr)
                        && arr.ValueKind == JsonValueKind.Array)
                        return arr.GetArrayLength();
                }
            }
            catch { /* malformed monster.json counts as zero pets */ }
            return 0;
        }

        private void SetLoading(bool loading)
        {
            progressBar.Visible = loading;
            btnPublish.Enabled = !loading && !string.IsNullOrEmpty(_action) &&
                (_action == "create_new" || _action == "update_existing") &&
                _currentStatus != "banned";
            btnUnpublish.Enabled = !loading && btnUnpublish.Visible && _currentStatus != "banned";
            btnManageContributors.Enabled = !loading && btnManageContributors.Visible;
        }
    }
}
