using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Oracle.DataAccess.Client; // 학교 실습용 오라클 참조 추가

namespace BOX.App
{
    public partial class MypageForm : Form
    {
        // 테스트용 로그인 계정 고정 (나중에 로그인 폼과 연결 시 변경)
        private string currentUserId = "user01";

        public MypageForm() : this("user01")
        {
        }

        public MypageForm(string userId)
        {
            currentUserId = userId;
            InitializeComponent();
            LoadUserInfo(); // 폼 로드 시 정보 불러오기
        }

        // ==========================================
        // 1. 사용자 정보 불러오기
        // ==========================================
        private void LoadUserInfo()
        {
            try
            {
                string sql = "SELECT name, phone FROM Users WHERE user_id = :userId";
                OracleParameter[] parameters = new OracleParameter[] {
                    new OracleParameter("userId", currentUserId)
                };

                DataTable dt = DBHelper.ExecuteQuery(sql, parameters);

                if (dt.Rows.Count > 0)
                {
                    lblUserId.Text = currentUserId;
                    lblUserName.Text = dt.Rows[0]["name"].ToString();
                    lblUserPhone.Text = dt.Rows[0]["phone"].ToString();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"정보를 불러오는 중 오류가 발생했습니다.\n{ex.Message}", "에러", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ==========================================
        // 2. 정보 수정 / 취소 / 저장 버튼 클릭 이벤트
        // ==========================================
        private void btnEdit_Click(object sender, EventArgs e)
        {
            txtEditName.Text = lblUserName.Text;
            txtEditPhone.Text = lblUserPhone.Text;

            lblUserName.Visible = false;
            lblUserPhone.Visible = false;
            btnEdit.Visible = false;

            txtEditName.Visible = true;
            txtEditPhone.Visible = true;
            btnCancel.Visible = true;
            btnSave.Visible = true;
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            txtEditName.Visible = false;
            txtEditPhone.Visible = false;
            btnCancel.Visible = false;
            btnSave.Visible = false;

            lblUserName.Visible = true;
            lblUserPhone.Visible = true;
            btnEdit.Visible = true;
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            string newName = txtEditName.Text.Trim();
            string newPhone = txtEditPhone.Text.Trim();

            if (string.IsNullOrEmpty(newName) || string.IsNullOrEmpty(newPhone))
            {
                MessageBox.Show("이름과 전화번호를 모두 입력해주세요.", "알림", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                string sql = "UPDATE Users SET name = :newName, phone = :newPhone WHERE user_id = :userId";
                OracleParameter[] parameters = new OracleParameter[]
                {
                    new OracleParameter("newName", newName),
                    new OracleParameter("newPhone", newPhone),
                    new OracleParameter("userId", currentUserId)
                };

                int result = DBHelper.ExecuteNonQuery(sql, parameters);

                if (result > 0)
                {
                    MessageBox.Show("정보가 성공적으로 수정되었습니다.", "수정 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    lblUserName.Text = newName;
                    lblUserPhone.Text = newPhone;
                    btnCancel_Click(sender, e); // 읽기 모드로 되돌림
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"DB 오류: {ex.Message}", "에러", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ==========================================
        // 3. 로그아웃 및 탈퇴 링크 이벤트
        // ==========================================
        // ==========================================
        // 5. 내 이용 기록 보기 버튼 클릭 이벤트
        // ==========================================
        private void btnMyHistory_Click(object sender, EventArgs e)
        {
            Form historyForm = new Form()
            {
                Text = $"[{currentUserId}] 님의 이용 기록",
                Width = 650,
                Height = 450,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false
            };

            Label lblSummary = new Label()
            {
                Left = 20,
                Top = 15,
                Width = 590,
                Height = 25,
                Font = new Font("맑은 고딕", 10, FontStyle.Bold),
                ForeColor = Color.RoyalBlue
            };

            DataGridView dgvHistory = new DataGridView()
            {
                Left = 20,
                Top = 48,
                Width = 595,
                Height = 305,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };

            Button btnClose = new Button()
            {
                Text = "닫기",
                Left = 535,
                Top = 365,
                Width = 80,
                DialogResult = DialogResult.OK
            };

            try
            {
                // 로그인한 사용자(currentUserId)의 기록만 최신순으로 조회
                string sql = @"
            SELECT TO_CHAR(s.created_at, 'YYYY-MM-DD HH24:MI:SS') AS 이용일시,
                   CASE WHEN s.locker_id IS NULL THEN '-'
                        ELSE '[' || NVL(b.branch_name, '지점미상') || '] ' || s.locker_id || '호' END AS 보관함,
                   CASE WHEN s.type IN ('RETRIEVE', '수령', 'RETRIEVED') THEN '수령'
                        WHEN s.type = 'STORE' THEN '보관'
                        WHEN s.type = 'LOGIN' THEN '로그인'
                        WHEN s.type = 'ERROR' THEN '오류'
                        ELSE s.type END AS 구분,
                   s.description AS 상세내용
            FROM SystemLogs s
            LEFT JOIN Lockers l ON s.locker_id = l.locker_id
            LEFT JOIN Branches b ON l.branch_id = b.branch_id
            WHERE s.user_id = :userId
            ORDER BY s.log_id DESC";

                OracleParameter[] parameters = new OracleParameter[]
                {
            new OracleParameter("userId", currentUserId)
                };

                DataTable dt = DBHelper.ExecuteQuery(sql, parameters);
                dgvHistory.DataSource = dt;

                lblSummary.Text = dt.Rows.Count > 0
                    ? $"총 {dt.Rows.Count}건의 이용 기록이 있습니다."
                    : "이용 기록이 없습니다.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"이용 기록을 불러오는 중 오류가 발생했습니다.\n{ex.Message}", "DB 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            historyForm.Controls.AddRange(new Control[] { lblSummary, dgvHistory, btnClose });
            historyForm.AcceptButton = btnClose;
            historyForm.ShowDialog(this);
        }

        private void lnkWithdraw_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            if (MessageBox.Show("정말 로그아웃 하시겠습니까?", "확인",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            try
            {
                // [선택] 실제 DB에서 회원 상태를 탈퇴(INACTIVE)로 바꿀 경우 아래 주석 해제
                /*
                DBHelper.ExecuteNonQuery(
                    "UPDATE Users SET status = 'INACTIVE' WHERE user_id = :id",
                    new OracleParameter[] { new OracleParameter("id", currentUserId) }
                );
                */

                MessageBox.Show("정상적으로 처리되었습니다. 로그인 화면으로 이동합니다.", "알림",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                // 열려 있는 모든 폼을 닫고 시작 폼(UserForm)으로 완전히 재시작
                Application.Restart();
            }
            catch (Exception ex)
            {
                MessageBox.Show("처리 중 오류가 발생했습니다.\n" + ex.Message, "오류",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}