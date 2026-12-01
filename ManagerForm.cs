using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Oracle.DataAccess.Client;

namespace BOX.App
{
    public partial class ManagerForm : Form
    {
        private bool isOldestFirst = false; // false: 최신순(DESC), true: 오래된순(ASC)
        // DB 연결 및 선택된 로그 ID 관리용 객체
        DBClass dbc = new DBClass();

        // 실시간 CCTV 화면 갱신용 타이머 및 현재 관제 상태 변수
        private Timer liveTimer = new Timer();
        private bool isLiveMode = false;
        private string currentLocker = "101호";
        private string currentBranch = "전체 지점";
        private string currentStatus = "NORMAL";
        private string currentDesc = "";

        // ==========================================================
        // 생성자: 폼 초기화 및 모든 컨트롤 이벤트 연결
        // ==========================================================
        public ManagerForm()
        {
            InitializeComponent();

            // 1) 날짜 조회 / 초기화 버튼 이벤트 연결
            btnDateFilter.Click += (s, e) =>
            {
                string bName = cmbBranch.SelectedItem?.ToString() ?? "전체";
                string lType = cmbLogType.SelectedItem?.ToString() ?? "전체";
                LoadLogs(lType, bName);
            };

            btnDateReset.Click += (s, e) =>
            {
                if (cmbYear.Items.Count > 0) cmbYear.SelectedIndex = 0;
                if (cmbMonth.Items.Count > 0) cmbMonth.SelectedIndex = 0;
                if (cmbDay.Items.Count > 0) cmbDay.SelectedIndex = 0;
                if (cmbHour.Items.Count > 0) cmbHour.SelectedIndex = 0;

                string bName = cmbBranch.SelectedItem?.ToString() ?? "전체";
                string lType = cmbLogType.SelectedItem?.ToString() ?? "전체";
                LoadLogs(lType, bName);
            };

            // 2) 빠른 분류 버튼 이벤트 연결
            btnFilterAll.Click += (s, e) => ApplyQuickFilter("전체");
            btnFilterStore.Click += (s, e) => ApplyQuickFilter("보관");
            btnFilterRetrieve.Click += (s, e) => ApplyQuickFilter("수령");
            btnFilterError.Click += (s, e) => ApplyQuickFilter("오류");
            btnFilterLogin.Click += (s, e) => ApplyQuickFilter("로그인");

            // 3) 통계 보기 버튼 이벤트 연결
            btnStats.Click -= btnStats_Click;
            btnStats.Click += btnStats_Click;

            // 4) 창을 X 버튼으로 닫을 때 숨겨진 다른 폼까지 완전히 종료
            this.FormClosed += (s, e) => Application.Exit();

            // 5) ListView 한 줄 전체 선택 활성화 및 행 클릭 이벤트 연결
            lvSystemLogs.FullRowSelect = true;
            lvSystemLogs.SelectedIndexChanged -= lvSystemLogs_SelectedIndexChanged;
            lvSystemLogs.SelectedIndexChanged += lvSystemLogs_SelectedIndexChanged;

            // 6) CCTV 시간 선택기 클릭 시 실시간 타이머 정지
            dtpCctvTime.Enter += (s, e) => { liveTimer.Stop(); isLiveMode = false; };
            dtpCctvTime.MouseDown += (s, e) => { liveTimer.Stop(); isLiveMode = false; };

            // 7) [시점 이동] 버튼 이벤트 연결
            btnTimeMove.Click -= btnTimeMove_Click;
            btnTimeMove.Click += btnTimeMove_Click;

            // 8) DB 연결 초기화
            dbc.DB_ObjCreate();
            dbc.DB_Open();

            // 9) CCTV 시간 선택기(DateTimePicker) 포맷 설정
            dtpCctvTime.Format = DateTimePickerFormat.Custom;
            dtpCctvTime.CustomFormat = "yyyy-MM-dd HH:mm:ss";
            dtpCctvTime.ShowUpDown = true;
            dtpCctvTime.ValueChanged += dtpCctvTime_ValueChanged;

            // 10) 실시간 CCTV 갱신 타이머 설정 (1초 간격)
            liveTimer.Interval = 1000;
            liveTimer.Tick += LiveTimer_Tick;
        }

        // ==========================================================
        // 폼 로드 시 초기 데이터 세팅
        // ==========================================================
        private void ManagerForm_Load(object sender, EventArgs e)
        {

            LoadBranches();
            InitDateFilters();

            // 기록 구분 콤보박스 한글로 통일
            cmbLogType.Items.Clear();
            cmbLogType.Items.AddRange(new object[] { "전체", "보관", "수령", "오류", "로그인" });
            cmbLogType.SelectedIndex = 0;

            LoadLogs("전체", "전체");
            StartLiveMode();
        }
        

        // ==========================================================
        // 날짜 필터(년/월/일/시간) 콤보박스 초기값 채우기
        // ==========================================================
        private void InitDateFilters()
        {
            cmbYear.Items.Clear();
            cmbYear.Items.Add("전체");
            for (int y = 2024; y <= DateTime.Now.Year; y++)
                cmbYear.Items.Add(y.ToString());
            cmbYear.SelectedIndex = 0;

            cmbMonth.Items.Clear();
            cmbMonth.Items.Add("전체");
            for (int m = 1; m <= 12; m++)
                cmbMonth.Items.Add(m.ToString("D2"));
            cmbMonth.SelectedIndex = 0;

            cmbDay.Items.Clear();
            cmbDay.Items.Add("전체");
            for (int d = 1; d <= 31; d++)
                cmbDay.Items.Add(d.ToString("D2"));
            cmbDay.SelectedIndex = 0;

            cmbHour.Items.Clear();
            cmbHour.Items.Add("전체");
            for (int h = 0; h <= 23; h++)
                cmbHour.Items.Add(h.ToString("D2"));
            cmbHour.SelectedIndex = 0;
        }

        // ==========================================================
        // DB에서 지점(Branches) 목록 가져와 콤보박스에 채우기
        // ==========================================================
        private void LoadBranches()
        {
            cmbBranch.Items.Clear();
            cmbBranch.Items.Add("전체");

            try
            {
                DataTable dt = DBHelper.ExecuteQuery("SELECT branch_name FROM Branches ORDER BY branch_id");
                foreach (DataRow row in dt.Rows)
                {
                    cmbBranch.Items.Add(row["branch_name"].ToString());
                }
            }
            catch
            {
                cmbBranch.Items.Add("부천대 본관점");
                cmbBranch.Items.Add("한길체육관점");
            }

            if (cmbBranch.Items.Count > 0)
                cmbBranch.SelectedIndex = 0;
        }

        // ==========================================================
        // 1. ListView 시스템 로그 조회 (유형 + 지점 + 년/월/일/시간 동적 필터)
        // ==========================================================
        private void LoadLogs(string logType, string branchName)
        {

            lvSystemLogs.Items.Clear();

            string sql = @"
                SELECT s.log_id,
                       TO_CHAR(s.created_at, 'YYYY-MM-DD HH24:MI:SS') AS created_str,
                       NVL(s.user_id, '-') AS user_str,
                       NVL(TO_CHAR(s.locker_id), '-') AS locker_str,
                       CASE WHEN UPPER(TRIM(s.type)) IN ('RETRIEVE', 'RETRIEVED', 'PICKUP', '수령') THEN '수령'
                            WHEN UPPER(TRIM(s.type)) IN ('STORE', 'STORED', 'RESERVE', 'RESERVED', 'DEPOSIT', '보관') THEN '보관'
                            WHEN UPPER(TRIM(s.type)) IN ('LOGIN', '로그인') THEN '로그인'
                            WHEN UPPER(TRIM(s.type)) IN ('LOGOUT', '로그아웃') THEN '로그아웃'
                            WHEN UPPER(TRIM(s.type)) IN ('ERROR', 'ERR', 'BROKEN', '오류') THEN '오류'
                            WHEN UPPER(TRIM(s.type)) IN ('RESOLVED', '조치완료') THEN '조치완료'
                            ELSE s.type END AS type_kr,
                       s.description,
                       NVL(b.branch_name, '시스템') AS branch_name
                FROM SystemLogs s
                LEFT JOIN Lockers l ON s.locker_id = l.locker_id
                LEFT JOIN Branches b ON l.branch_id = b.branch_id
                WHERE 1=1";

            // [필터 1] 기록 유형 (영어/한글 모두 호환)
            if (logType == "수령")
                sql += " AND UPPER(TRIM(s.type)) IN ('RETRIEVE', 'RETRIEVED', 'PICKUP', '수령')";
            else if (logType == "보관")
                sql += " AND UPPER(TRIM(s.type)) IN ('STORE', 'STORED', 'RESERVE', 'RESERVED', 'DEPOSIT', '보관')";
            else if (logType == "오류")
                sql += " AND UPPER(TRIM(s.type)) IN ('ERROR', 'ERR', 'BROKEN', '오류')";
            else if (logType == "로그인")
                sql += " AND UPPER(TRIM(s.type)) IN ('LOGIN', '로그인')";
            else if (logType != "전체" && !string.IsNullOrEmpty(logType))
                sql += $" AND s.type = '{logType.Replace("'", "''")}'";

            // [필터 1] 기록 유형 (영어/한글 모두 호환)
            if (logType == "RETRIEVE" || logType == "수령")
                sql += " AND s.type IN ('RETRIEVE', 'RETRIEVED', '수령')";
            else if (logType == "STORE" || logType == "보관")
                sql += " AND s.type IN ('STORE', 'STORED', '보관')";
            else if (logType == "ERROR" || logType == "오류")
                sql += " AND s.type IN ('ERROR', '오류')";
            else if (logType == "LOGIN" || logType == "로그인")
                sql += " AND s.type IN ('LOGIN', '로그인')";
            else if (logType != "전체" && !string.IsNullOrEmpty(logType))
                sql += $" AND s.type = '{logType.Replace("'", "''")}'";

            // [필터 2] 지점명
            if (branchName != "전체" && !string.IsNullOrEmpty(branchName))
                sql += $" AND NVL(b.branch_name, '시스템') = '{branchName.Replace("'", "''")}'";

            // [필터 3] 년도 / 월 / 일 / 시간
            string selYear = cmbYear.SelectedItem?.ToString() ?? "전체";
            string selMonth = cmbMonth.SelectedItem?.ToString() ?? "전체";
            string selDay = cmbDay.SelectedItem?.ToString() ?? "전체";
            string selHour = cmbHour.SelectedItem?.ToString() ?? "전체";

            if (selYear != "전체")
                sql += $" AND TO_CHAR(s.created_at, 'YYYY') = '{selYear}'";

            if (selMonth != "전체")
                sql += $" AND TO_CHAR(s.created_at, 'MM') = '{selMonth}'";

            if (selDay != "전체")
                sql += $" AND TO_CHAR(s.created_at, 'DD') = '{selDay}'";

            if (selHour != "전체")
                sql += $" AND TO_CHAR(s.created_at, 'HH24') = '{selHour}'";

            string orderDir = isOldestFirst ? "ASC" : "DESC";
            sql += $" ORDER BY s.created_at {orderDir}, s.log_id {orderDir}";
            DataTable dt = DBHelper.ExecuteQuery(sql);

            foreach (DataRow row in dt.Rows)
            {
                ListViewItem item = new ListViewItem(row["log_id"].ToString());
                item.SubItems.Add(row["created_str"].ToString());
                item.SubItems.Add(row["user_str"].ToString());

                string l_str = row["locker_str"].ToString();
                if (l_str == "-")
                    item.SubItems.Add("-");
                else
                    item.SubItems.Add($"[{row["branch_name"]}] {l_str}호");

                string typeStr = row["type_kr"].ToString();
                item.SubItems.Add(typeStr);
                item.SubItems.Add(row["description"].ToString());

                if (typeStr == "오류" || typeStr == "ERROR")
                {
                    item.ForeColor = Color.Red;
                }

                lvSystemLogs.Items.Add(item);
            }
        }

        // ==========================================================
        // 2. ListView 행 클릭 시 -> 해당 시점의 과거 녹화(REPLAY) CCTV 표시
        // ==========================================================
        private void lvSystemLogs_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (lvSystemLogs.SelectedItems.Count == 0) return;

            liveTimer.Stop();
            isLiveMode = false;

            ListViewItem item = lvSystemLogs.SelectedItems[0];
            dbc.SelectedLogId = Convert.ToInt32(item.SubItems[0].Text);

            string timeStr = item.SubItems[1].Text;
            string fullLockerStr = item.SubItems[3].Text;
            currentStatus = item.SubItems[4].Text;
            currentDesc = item.SubItems[5].Text;

            if (fullLockerStr.Contains("]"))
            {
                int endIdx = fullLockerStr.IndexOf("]");
                currentBranch = fullLockerStr.Substring(1, endIdx - 1);
                currentLocker = fullLockerStr.Substring(endIdx + 1).Trim();
            }
            else
            {
                currentBranch = "시스템";
                currentLocker = "-";
            }

            if (DateTime.TryParse(timeStr, out DateTime parsedTime))
            {
                dtpCctvTime.Value = parsedTime;
            }

            UpdateCctvLabels();
            DrawCctvScreen(currentLocker, currentStatus, dtpCctvTime.Value.ToString("yyyy-MM-dd HH:mm:ss"), false, currentDesc);
        }

        // ==========================================================
        // 3. [시점 이동] 버튼 클릭 시 -> 선택한 시간 ±30분 이내 가장 가까운 로그 조회
        // ==========================================================
        private void btnTimeMove_Click(object sender, EventArgs e)
        {
            liveTimer.Stop();
            isLiveMode = false;

            string selectedTime = dtpCctvTime.Value.ToString("yyyy-MM-dd HH:mm:ss");

            try
            {
                string sql = $@"
                    SELECT * FROM (
                        SELECT NVL(TO_CHAR(s.locker_id), '-') AS locker_str,
                               s.type,
                               s.description,
                               NVL(b.branch_name, '시스템') AS branch_name
                        FROM SystemLogs s
                        LEFT JOIN Lockers l ON s.locker_id = l.locker_id
                        LEFT JOIN Branches b ON l.branch_id = b.branch_id
                        WHERE ABS(s.created_at - TO_DATE('{selectedTime}', 'YYYY-MM-DD HH24:MI:SS')) <= (30 / 1440)
                        ORDER BY ABS(s.created_at - TO_DATE('{selectedTime}', 'YYYY-MM-DD HH24:MI:SS')) ASC
                    ) WHERE ROWNUM = 1";

                DataTable dt = DBHelper.ExecuteQuery(sql);

                if (dt != null && dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];
                    string l_str = row["locker_str"].ToString();
                    currentLocker = (l_str == "-") ? "-" : $"{l_str}호";
                    currentBranch = row["branch_name"].ToString();
                    currentStatus = row["type"].ToString();
                    currentDesc = row["description"].ToString();
                }
                else
                {
                    currentBranch = cmbBranch.SelectedItem?.ToString() ?? "전체 지점";
                    currentLocker = "-";
                    currentStatus = "정상";
                    currentDesc = "해당 시점 특이사항 없음";
                }
            }
            catch
            {
                currentStatus = "정상";
                currentDesc = "해당 시점 녹화 재생";
            }

            UpdateCctvLabels();
            DrawCctvScreen(currentLocker, currentStatus, selectedTime, false, currentDesc);
        }

        // CCTV 하단 감시 구역 및 센서 상태 라벨 갱신
        private void UpdateCctvLabels()
        {
            lblCctvLocation.Text = $"감시 구역: {currentBranch} 무인택배 부스";

            if (currentStatus == "오류" || currentStatus == "ERROR")
            {
                lblCctvStatus.Text = $"센서 상태: ⚠ {currentDesc} (오류)";
                lblCctvStatus.ForeColor = Color.Red;
            }
            else
            {
                lblCctvStatus.Text = $"센서 상태: ✔ {currentDesc} ({currentStatus})";
                lblCctvStatus.ForeColor = Color.SeaGreen;
            }
        }

        private void dtpCctvTime_ValueChanged(object sender, EventArgs e)
        {
            if (!isLiveMode)
            {
                string selectedTime = dtpCctvTime.Value.ToString("yyyy-MM-dd HH:mm:ss");
                DrawCctvScreen(currentLocker, currentStatus, selectedTime, false, currentDesc);
            }
        }

        private void btnLiveNow_Click(object sender, EventArgs e)
        {
            StartLiveMode();
        }

        private void StartLiveMode()
        {
            isLiveMode = true;
            currentStatus = "LIVE";
            currentDesc = "";
            dtpCctvTime.Value = DateTime.Now;

            string selectedBranch = cmbBranch.SelectedItem?.ToString() ?? "전체 지점";
            lblCctvLocation.Text = $"감시 구역: {selectedBranch} 실시간 모니터링 (LIVE)";
            lblCctvStatus.Text = "센서 상태: ✔ 현재 모든 보관함 센서 정상 작동 중";
            lblCctvStatus.ForeColor = Color.RoyalBlue;

            DrawCctvScreen("-", "LIVE", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), true, "");
            liveTimer.Start();
        }

        private void LiveTimer_Tick(object sender, EventArgs e)
        {
            if (isLiveMode)
            {
                dtpCctvTime.Value = DateTime.Now;
                DrawCctvScreen("-", "LIVE", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), true, "");
            }
        }

        // ==========================================================
        // GDI+를 이용한 가상 CCTV 화면 렌더링
        // ==========================================================
        private void DrawCctvScreen(string lockerNo, string logType, string timeStr, bool isLive, string desc = "")
        {
            bool isError = (logType == "오류" || logType == "ERROR");

            Bitmap bmp = new Bitmap(380, 220);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(28, 33, 43));

                if (isError)
                {
                    using (Pen errPen = new Pen(Color.Red, 4))
                    {
                        g.DrawRectangle(errPen, 2, 2, 376, 216);
                    }
                }

                int startX = 45, startY = 55;
                string[] lockers = { "101호", "102호", "103호", "104호", "105호" };

                using (Font lockerFont = new Font("맑은 고딕", 9, FontStyle.Bold))
                using (Font warnFont = new Font("맑은 고딕", 8, FontStyle.Bold))
                using (Font camFont = new Font("Consolas", 10, FontStyle.Bold))
                using (Font timeFont = new Font("Consolas", 9, FontStyle.Bold))
                using (Font footerFont = new Font("맑은 고딕", 9, FontStyle.Bold))
                {
                    for (int i = 0; i < lockers.Length; i++)
                    {
                        Rectangle rect = new Rectangle(startX + (i * 58), startY, 52, 110);
                        bool isTarget = (lockers[i] == lockerNo);

                        Brush boxBrush = Brushes.DimGray;
                        if (isTarget)
                        {
                            boxBrush = isError ? Brushes.Crimson : Brushes.SteelBlue;
                        }

                        g.FillRectangle(boxBrush, rect);
                        g.DrawRectangle(Pens.Silver, rect);
                        g.DrawString(lockers[i], lockerFont, Brushes.White, rect.X + 6, rect.Y + 40);

                        if (isTarget && isError)
                        {
                            g.DrawString("⚠오류", warnFont, Brushes.Yellow, rect.X + 5, rect.Y + 65);
                        }
                    }

                    Brush recBrush = isLive ? Brushes.LimeGreen : Brushes.Red;
                    string modeText = isLive ? "LIVE" : "REPLAY";
                    string camText = (lockerNo == "-") ? "CAM-ALL" : $"CAM-{lockerNo.Replace("호", "")}";

                    g.FillEllipse(recBrush, 12, 12, 12, 12);
                    g.DrawString($"{camText} ({modeText})", camFont, Brushes.White, 30, 10);
                    g.DrawString(timeStr, timeFont, Brushes.Yellow, 225, 11);

                    string footerText = isLive
                        ? "[실시간 관제 중] 이상 없음"
                        : (isError
                            ? $"[오류 감지] ⚠ {(string.IsNullOrEmpty(desc) ? "보관함 문 열림 센서 오류" : desc)}"
                            : (lockerNo == "-" ? $"[과거 기록] {desc}" : $"[과거 기록] {lockerNo} 작업 시점 재생 중"));

                    Brush footerBrush = isError ? Brushes.Yellow : Brushes.LightGreen;
                    g.DrawString(footerText, footerFont, footerBrush, 15, 185);
                }
            }

            Image oldImg = picCCTV.Image;
            picCCTV.Image = bmp;
            oldImg?.Dispose();
        }

        private void btnFilterSearch_Click(object sender, EventArgs e)
        {
            string bName = cmbBranch.SelectedItem?.ToString() ?? "전체";
            string lType = cmbLogType.SelectedItem?.ToString() ?? "전체";
            LoadLogs(lType, bName);
            StartLiveMode();
        }

        // ==========================================================
        // 선택된 로그 기록 삭제
        // ==========================================================
        private void btnDeleteRecord_Click(object sender, EventArgs e)
        {
    
            if (lvSystemLogs.SelectedItems.Count == 0)
            {
                MessageBox.Show("삭제할 기록을 먼저 선택해주세요.", "알림", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            dbc.SelectedLogId = Convert.ToInt32(lvSystemLogs.SelectedItems[0].SubItems[0].Text);

            if (MessageBox.Show($"로그 번호 [{dbc.SelectedLogId}] 기록을 삭제하시겠습니까?\n(연결된 보관함도 빈 상태로 복구됩니다.)", "삭제 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                // 1) 삭제할 로그에 연결된 보관함 번호(locker_id) 확인
                object lockerObj = DBHelper.ExecuteScalar($"SELECT locker_id FROM SystemLogs WHERE log_id = {dbc.SelectedLogId}");

                // 2) 보관함 번호가 있으면 해당 보관함을 빈 상태('EMPTY')로 복구
                if (lockerObj != null && lockerObj != DBNull.Value)
                {
                    int lockerId = Convert.ToInt32(lockerObj);
                    DBHelper.ExecuteNonQuery($"UPDATE Lockers SET status = 'EMPTY' WHERE locker_id = {lockerId}");
                }

                // 3) 로그 기록 삭제
                DBHelper.ExecuteNonQuery($"DELETE FROM SystemLogs WHERE log_id = {dbc.SelectedLogId}");

                MessageBox.Show("기록 삭제 및 보관함 복구가 완료되었습니다.", "완료", MessageBoxButtons.OK, MessageBoxIcon.Information);

                string bName = cmbBranch.SelectedItem?.ToString() ?? "전체";
                string lType = cmbLogType.SelectedItem?.ToString() ?? "전체";
                LoadLogs(lType, bName);
                StartLiveMode();
            }
        
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }

        // ==========================================================
        // 신규 지점 등록 팝업창
        // ==========================================================
        private void btnAddBranch_Click(object sender, EventArgs e)
        {
            Form popup = new Form()
            {
                Width = 340,
                Height = 230,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                Text = "신규 지점 등록",
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false
            };

            Label lblName = new Label() { Left = 20, Top = 23, Text = "지점명 *", Width = 65 };
            TextBox txtName = new TextBox() { Left = 90, Top = 20, Width = 210 };

            Label lblAddr = new Label() { Left = 20, Top = 63, Text = "주소", Width = 65 };
            TextBox txtAddr = new TextBox() { Left = 90, Top = 60, Width = 210 };

            Label lblContact = new Label() { Left = 20, Top = 103, Text = "연락처", Width = 65 };
            TextBox txtContact = new TextBox() { Left = 90, Top = 100, Width = 210 };

            Button btnSave = new Button() { Text = "등록", Left = 135, Width = 80, Top = 145 };
            Button btnCancel = new Button() { Text = "취소", Left = 220, Width = 80, Top = 145, DialogResult = DialogResult.Cancel };

            btnSave.Click += (s, ev) =>
            {
                string branchName = txtName.Text.Trim();
                string address = txtAddr.Text.Trim();
                string contact = txtContact.Text.Trim();

                if (string.IsNullOrEmpty(branchName))
                {
                    MessageBox.Show("지점명을 입력해주세요.", "입력 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtName.Focus();
                    return;
                }

                try
                {
                    string sql = @"
                        INSERT INTO Branches (branch_id, branch_name, address, contact)
                        VALUES ((SELECT NVL(MAX(branch_id), 0) + 1 FROM Branches), :name, :addr, :contact)";

                    OracleParameter[] parameters = new OracleParameter[]
                    {
                        new OracleParameter("name", branchName),
                        new OracleParameter("addr", address),
                        new OracleParameter("contact", contact)
                    };

                    DBHelper.ExecuteNonQuery(sql, parameters);

                    MessageBox.Show($"[{branchName}] 지점이 등록되었습니다.", "등록 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    LoadBranches();
                    popup.DialogResult = DialogResult.OK;
                    popup.Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"지점 등록 중 오류가 발생했습니다.\n{ex.Message}", "DB 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            popup.Controls.AddRange(new Control[] { lblName, txtName, lblAddr, txtAddr, lblContact, txtContact, btnSave, btnCancel });
            popup.AcceptButton = btnSave;
            popup.CancelButton = btnCancel;

            popup.ShowDialog(this);
        }

        // ==========================================================
        // 빠른 분류 버튼 클릭 시 필터 적용 및 콤보박스 동기화
        // ==========================================================
        private void ApplyQuickFilter(string logType)
        {
            string bName = cmbBranch.SelectedItem?.ToString() ?? "전체";
            LoadLogs(logType, bName);

            int idx = cmbLogType.Items.IndexOf(logType);
            if (idx >= 0) cmbLogType.SelectedIndex = idx;
        }

        // ==========================================================
        // 통계 보기 팝업 (전체 요약 / 기록 구분별 / 지점별 현황)
        // ==========================================================
        private void btnStats_Click(object sender, EventArgs e)
        {
            Form statsForm = new Form()
            {
                Text = "시스템 이용 및 오류 통계",
                Width = 520,
                Height = 520,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false
            };

            Label lblSummary = new Label()
            {
                Left = 20,
                Top = 15,
                Width = 460,
                Height = 40,
                Font = new Font("맑은 고딕", 10, FontStyle.Bold)
            };

            Label lblTypeTitle = new Label() { Left = 20, Top = 65, Text = "■ 기록 구분별 통계", AutoSize = true, Font = new Font("맑은 고딕", 9, FontStyle.Bold) };
            DataGridView dgvType = new DataGridView()
            {
                Left = 20,
                Top = 88,
                Width = 465,
                Height = 140,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };

            Label lblBranchTitle = new Label() { Left = 20, Top = 245, Text = "■ 지점별 로그 및 오류 현황", AutoSize = true, Font = new Font("맑은 고딕", 9, FontStyle.Bold) };
            DataGridView dgvBranch = new DataGridView()
            {
                Left = 20,
                Top = 268,
                Width = 465,
                Height = 155,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };

            Button btnCloseStats = new Button() { Text = "닫기", Left = 405, Top = 435, Width = 80, DialogResult = DialogResult.OK };

            try
            {
                // 1) 전체 요약 쿼리
                DataTable dtSummary = DBHelper.ExecuteQuery(@"
                    SELECT COUNT(*) AS total_cnt,
                           SUM(CASE WHEN type IN ('오류', 'ERROR') THEN 1 ELSE 0 END) AS err_cnt
                    FROM SystemLogs");

                if (dtSummary.Rows.Count > 0)
                {
                    string total = dtSummary.Rows[0]["total_cnt"].ToString();
                    string err = dtSummary.Rows[0]["err_cnt"].ToString();
                    lblSummary.Text = $"총 시스템 기록: {total}건  |  오류 발생: {err}건";
                    lblSummary.ForeColor = (err != "0") ? Color.Crimson : Color.RoyalBlue;
                }

                // 2) 기록 유형별 집계 쿼리 (한글 통일)
                DataTable dtType = DBHelper.ExecuteQuery(@"
                    SELECT CASE WHEN type IN ('RETRIEVE', 'RETRIEVED', '수령') THEN '수령'
                                WHEN type IN ('STORE', 'STORED', '보관') THEN '보관'
                                WHEN type IN ('ERROR', '오류') THEN '오류'
                                WHEN type IN ('LOGIN', '로그인') THEN '로그인'
                                ELSE type END AS 구분,
                           COUNT(*) AS 건수
                    FROM SystemLogs
                    GROUP BY CASE WHEN type IN ('RETRIEVE', 'RETRIEVED', '수령') THEN '수령'
                                  WHEN type IN ('STORE', 'STORED', '보관') THEN '보관'
                                  WHEN type IN ('ERROR', '오류') THEN '오류'
                                  WHEN type IN ('LOGIN', '로그인') THEN '로그인'
                                  ELSE type END
                    ORDER BY 건수 DESC");
                dgvType.DataSource = dtType;

                // 3) 지점별 집계 쿼리
                DataTable dtBranch = DBHelper.ExecuteQuery(@"
                    SELECT NVL(b.branch_name, '시스템(공통)') AS 지점명,
                           COUNT(*) AS 전체기록,
                           SUM(CASE WHEN s.type IN ('오류', 'ERROR') THEN 1 ELSE 0 END) AS 오류건수
                    FROM SystemLogs s
                    LEFT JOIN Lockers l ON s.locker_id = l.locker_id
                    LEFT JOIN Branches b ON l.branch_id = b.branch_id
                    GROUP BY NVL(b.branch_name, '시스템(공통)')
                    ORDER BY 전체기록 DESC");
                dgvBranch.DataSource = dtBranch;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"통계 조회 중 오류 발생:\n{ex.Message}", "DB 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            statsForm.Controls.AddRange(new Control[] { lblSummary, lblTypeTitle, dgvType, lblBranchTitle, dgvBranch, btnCloseStats });
            statsForm.ShowDialog(this);
        }

        
       private void btnOldest_Click(object sender, EventArgs e)
        {
            isOldestFirst = !isOldestFirst;
            btnOldest.Text = isOldestFirst ? "최신순" : "오래된순";

            string bName = cmbBranch.SelectedItem?.ToString() ?? "전체";
            string lType = cmbLogType.SelectedItem?.ToString() ?? "전체";
            LoadLogs(lType, bName);
        }
    }
    
}