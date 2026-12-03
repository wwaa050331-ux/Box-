using System;
using System.Data;
using System.Windows.Forms;
using Oracle.DataAccess.Client;

namespace BOX.App
{
    public partial class BranchForm : Form
    {
        private readonly string currentUserId;
        private int selectedBranchId;
        private string selectedBranchName;

        public BranchForm() : this("user01")
        {
        }

        public BranchForm(string userId)
        {
            currentUserId = userId;
            InitializeComponent();

            // 다른 창(보관 신청/수령)을 닫고 이 창으로 돌아올 때마다 잔여 수 자동 갱신
            this.Activated += (s, e) =>
            {
                if (dgvBranches.DataSource != null)
                    RefreshCurrentView();
            };
        }

        // ==========================================
        // 1. 폼 로드 시 실행
        // ==========================================
        private void BranchForm_Load(object sender, EventArgs e)
        {
            dgvBranches.AllowUserToAddRows = false;
            dgvBranches.ReadOnly = true;
            dgvBranches.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvBranches.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

            if (comboSearch.Items.Count > 1) comboSearch.SelectedIndex = 1; // "전체" 선택

            RefreshCurrentView(); // 창 열리자마자 DB 최신 잔여 수 조회
        }

        // ==========================================
        // 2. DB에서 지점 목록 불러오기 (검색어 + 지역 필터)
        // ==========================================
        private void LoadBranchData(string regionFilter, string keyword)
        {
            try
            {
                string sql = @"
                    SELECT 
                        b.branch_id AS ""지점번호"",
                        b.branch_name AS ""지점명"", 
                        b.address AS ""주소"", 
                        b.contact AS ""연락처"",
                        NVL(l.total_cnt, 0) AS ""전체"",
                        NVL(l.empty_cnt, 0) AS ""잔여""
                    FROM Branches b
                    LEFT JOIN (
                        SELECT branch_id, 
                               COUNT(*) AS total_cnt,
                               SUM(CASE WHEN status = 'EMPTY' THEN 1 ELSE 0 END) AS empty_cnt
                        FROM Lockers
                        GROUP BY branch_id
                    ) l ON b.branch_id = l.branch_id
                    WHERE b.branch_name LIKE '%' || :keyword || '%'";

                if (regionFilter != "전체" && !string.IsNullOrEmpty(regionFilter))
                {
                    sql += " AND b.address LIKE '%' || :region || '%'";
                }

                sql += " ORDER BY b.branch_name";

                OracleParameter[] parameters;
                if (regionFilter != "전체" && !string.IsNullOrEmpty(regionFilter))
                {
                    parameters = new OracleParameter[] {
                        new OracleParameter("keyword", keyword),
                        new OracleParameter("region", regionFilter)
                    };
                }
                else
                {
                    parameters = new OracleParameter[] {
                        new OracleParameter("keyword", keyword)
                    };
                }

                DataTable dt = DBHelper.ExecuteQuery(sql, parameters);

                // 기존 바인딩을 완전히 비운 뒤 새로 연결
                dgvBranches.DataSource = null;
                dgvBranches.DataSource = dt;
                dgvBranches.Refresh();

                if (dgvBranches.Columns.Contains("지점번호")) dgvBranches.Columns["지점번호"].Visible = false;
                if (dgvBranches.Columns.Contains("연락처")) dgvBranches.Columns["연락처"].Visible = false;

                AdjustDataGridViewHeight();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"목록을 불러오는 중 오류가 발생했습니다.\n{ex.Message}", "에러", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RefreshCurrentView()
        {
            int prevBranchId = selectedBranchId;
            string region = comboSearch.SelectedItem != null ? comboSearch.SelectedItem.ToString() : "전체";
            string keyword = txtSearch.Text.Trim();

            LoadBranchData(region, keyword);

            bool updated = false;
            if (prevBranchId > 0)
            {
                foreach (DataGridViewRow row in dgvBranches.Rows)
                {
                    if (row.Cells["지점번호"].Value != null &&
                        Convert.ToInt32(row.Cells["지점번호"].Value) == prevBranchId)
                    {
                        row.Selected = true;
                        UpdateDetailLabels(row);
                        updated = true;
                        break;
                    }
                }
            }

            // 이전에 선택된 지점이 없으면 첫 번째 행 기준으로 하단 숫자 갱신
            if (!updated && dgvBranches.Rows.Count > 0)
            {
                dgvBranches.Rows[0].Selected = true;
                UpdateDetailLabels(dgvBranches.Rows[0]);
            }
        }

      
        // ==========================================
        // 현재 목록 및 선택된 지점의 잔여 수 즉시 새로고침
        // ==========================================
   

        // ==========================================
        // 3. 버튼 및 검색 이벤트
        // ==========================================
        private void btnSearch_Click(object sender, EventArgs e)
        {
            string region = comboSearch.SelectedItem != null ? comboSearch.SelectedItem.ToString() : "전체";
            string keyword = txtSearch.Text.Trim();

            LoadBranchData(region, keyword);
            ClearDetailLabels();
        }

        private void txtSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                btnSearch_Click(sender, e);
            }
        }

        private void btnRefresh_Click(object sender, EventArgs e)
        {
        
            // 화면을 비우지 않고 DB에서 현재 잔여/사용중 개수를 즉시 다시 조회
            RefreshCurrentView();
        
        }

        // ==========================================
        // 4. 표(DataGridView) 클릭 시 하단 라벨에 대입
        // ==========================================
        private void dgvBranches_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            UpdateDetailLabels(dgvBranches.Rows[e.RowIndex]);
        }

        private void UpdateDetailLabels(DataGridViewRow row)
        {
            selectedBranchId = Convert.ToInt32(row.Cells["지점번호"].Value);
            selectedBranchName = Convert.ToString(row.Cells["지점명"].Value);

            lblSelectedName.Text = selectedBranchName;
            lblSelectedAddress.Text = "주소: " + row.Cells["주소"].Value.ToString();
            lblSelectedPhone.Text = "연락처: " + row.Cells["연락처"].Value.ToString();

            int total = Convert.ToInt32(row.Cells["전체"].Value);
            int available = Convert.ToInt32(row.Cells["잔여"].Value);
            int inUse = total - available;

            lblTotal.Text = total.ToString();
            lblAvailable.Text = available.ToString();
            lblInUse.Text = inUse.ToString();
        }

        // ==========================================
        // 5. 그리드뷰 높이 자동 조절 함수
        // ==========================================
        private void AdjustDataGridViewHeight()
        {
            int totalHeight = dgvBranches.ColumnHeadersHeight;

            foreach (DataGridViewRow row in dgvBranches.Rows)
            {
                totalHeight += row.Height;
            }
            totalHeight += 5;

            int maxHeight = 250;

            if (totalHeight > maxHeight)
            {
                dgvBranches.Height = maxHeight;
                dgvBranches.ScrollBars = ScrollBars.Vertical;
            }
            else
            {
                dgvBranches.Height = Math.Max(totalHeight, 50);
                dgvBranches.ScrollBars = ScrollBars.None;
            }
        }

        private void ClearDetailLabels()
        {
            selectedBranchId = 0;
            selectedBranchName = null;
            lblSelectedName.Text = "선택된 지점 없음";
            lblSelectedAddress.Text = "주소: ";
            lblSelectedPhone.Text = "연락처: ";
            lblTotal.Text = "0";
            lblAvailable.Text = "0";
            lblInUse.Text = "0";
        }

        private void comboSearch_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (comboSearch.SelectedItem == null) return;

            string region = comboSearch.SelectedItem.ToString();
            string keyword = txtSearch.Text.Trim();

            LoadBranchData(region, keyword);
            ClearDetailLabels();
        }

        private void btnParcelRequest_Click(object sender, EventArgs e)
        {
            if (selectedBranchId == 0 || string.IsNullOrWhiteSpace(selectedBranchName))
            {
                MessageBox.Show("먼저 신청할 지점을 목록에서 선택해주세요.", "지점 선택", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (ParcelForm parcelForm = new ParcelForm(currentUserId, selectedBranchId, selectedBranchName))
            {
                Hide();
                parcelForm.ShowDialog(this);
                Show();
            }

            RefreshCurrentView();
        }

        private void button2_Click(object sender, EventArgs e)
        {
            if (selectedBranchId == 0 || string.IsNullOrWhiteSpace(selectedBranchName))
            {
                MessageBox.Show("먼저 신청할 지점을 목록에서 선택해주세요.", "지점 선택", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (this.MdiParent != null)
            {
                foreach (Form openForm in this.MdiParent.MdiChildren)
                {
                    if (openForm is ParcelForm)
                    {
                        openForm.Close();
                        break;
                    }
                }

                ParcelForm parcelForm = new ParcelForm(currentUserId, selectedBranchId, selectedBranchName);
                parcelForm.MdiParent = this.MdiParent;
                // ParcelForm이 닫히는 순간 잔여 보관함 수 자동 새로고침
                parcelForm.FormClosed += (s, ev) => RefreshCurrentView();
                parcelForm.Show();
            }
            else
            {
                using (ParcelForm parcelForm = new ParcelForm(currentUserId, selectedBranchId, selectedBranchName))
                {
                    Hide();
                    parcelForm.ShowDialog(this);
                    Show();
                }

                RefreshCurrentView();
            }
        }
    }
}