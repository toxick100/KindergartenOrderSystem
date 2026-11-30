using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Kindergarten15
{
    public class MainForm : Form
    {
        private DataGridView grid = new DataGridView();
        private TextBox search = new TextBox();
        private ComboBox category = new ComboBox();
        private ComboBox sort = new ComboBox();
        private Label status = new Label();
        private PictureBox preview = new PictureBox();
        private Label productInfo = new Label();
        private Button loginButton = new Button();
        private Button logoutButton = new Button();
        private Button orderButton = new Button();
        private Button ordersButton = new Button();
        private Button addOrderButton = new Button();
        private DataTable catalog;
        private int? currentUserId;
        private string currentRole = "Гость";
        private string currentFio = "Гость";
        private const string Accent = "#70B2AF";

        public MainForm()
        {
            Text = "МБДОУ «Детский сад №15» — учёт товаров и заказов";
            Width = 1250; Height = 760; MinimumSize = new Size(950, 600);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Calibri", 10);
            BuildInterface();
            Load += (s, e) => { LoadCategories(); LoadCatalog(); UpdateAccess(); };
        }
        private void BuildInterface()
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 72, BackColor = Color.FromArgb(210,246,231) };
            var logo = new Label { Text = "ДЕТСКИЙ САД №15\nСистема учёта товаров и заказов", AutoSize = true, Font = new Font("Calibri", 16, FontStyle.Bold), Location = new Point(18, 12) };
            status.Text = "Вы вошли как: Гость"; status.AutoSize = true; status.Anchor = AnchorStyles.Top | AnchorStyles.Right; status.Location = new Point(800, 25);
            loginButton.Text = "Войти"; loginButton.Width = 85; loginButton.Location = new Point(1050, 18); loginButton.Click += Login;
            logoutButton.Text = "Выйти"; logoutButton.Width = 85; logoutButton.Location = new Point(1140, 18); logoutButton.Click += (s,e) => { currentUserId=null; currentRole="Гость"; currentFio="Гость"; UpdateAccess(); LoadCatalog(); };
            header.Controls.AddRange(new Control[] { logo, status, loginButton, logoutButton }); Controls.Add(header);
            var toolbar = new Panel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(12), BackColor = Color.White };
            toolbar.Controls.Add(new Label { Text = "Поиск:", AutoSize = true, Location = new Point(12, 19) });
            search.Location = new Point(70, 13); search.Width = 280; search.TextChanged += (s,e) => ApplyFilters(); toolbar.Controls.Add(search);
            toolbar.Controls.Add(new Label { Text = "Категория:", AutoSize = true, Location = new Point(370, 19) });
            category.Location = new Point(445, 13); category.Width = 230; category.DropDownStyle = ComboBoxStyle.DropDownList; category.SelectedIndexChanged += (s,e) => ApplyFilters(); toolbar.Controls.Add(category);
            toolbar.Controls.Add(new Label { Text = "Цена:", AutoSize = true, Location = new Point(700, 19) });
            sort.Location = new Point(750, 13); sort.Width = 180; sort.DropDownStyle = ComboBoxStyle.DropDownList; sort.Items.AddRange(new object[] { "Без сортировки", "По возрастанию", "По убыванию" }); sort.SelectedIndex = 0; sort.SelectedIndexChanged += (s,e) => ApplyFilters(); toolbar.Controls.Add(sort);
            orderButton.Text = "Оформить заказ"; orderButton.Location = new Point(950, 11); orderButton.Width = 140; orderButton.Click += CreateOrder; toolbar.Controls.Add(orderButton);
            ordersButton.Text = "Заказы"; ordersButton.Location = new Point(1098, 11); ordersButton.Width = 100; ordersButton.Click += ShowOrders; toolbar.Controls.Add(ordersButton);
            Controls.Add(toolbar);
            grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = false; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.BackgroundColor = Color.White; grid.RowPrePaint += HighlightLowStock; grid.SelectionChanged += (s,e) => UpdatePreview(); grid.CellDoubleClick += (s,e) => { if (e.RowIndex>=0 && currentUserId.HasValue) CreateOrder(s,e); };
            Controls.Add(grid);
            var previewPanel = new Panel { Dock = DockStyle.Right, Width = 245, BackColor = Color.FromArgb(248, 252, 249), Padding = new Padding(12) };
            preview = new PictureBox { Dock = DockStyle.Top, Height = 190, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
            productInfo = new Label { Dock = DockStyle.Fill, Text = "Выберите товар в каталоге", AutoSize = false, Padding = new Padding(4), TextAlign = ContentAlignment.TopLeft };
            previewPanel.Controls.Add(productInfo); previewPanel.Controls.Add(preview); Controls.Add(previewPanel);
            grid.BringToFront(); previewPanel.BringToFront(); toolbar.BringToFront(); header.BringToFront();
        }
        private void LoadCategories()
        {
            try { var t=DataAccess.Query("SELECT CategoryId,CategoryName FROM Categories ORDER BY CategoryName"); category.Items.Clear(); category.Items.Add(new CategoryItem(0,"Все категории")); foreach(DataRow r in t.Rows) category.Items.Add(new CategoryItem(Convert.ToInt32(r[0]),r[1].ToString())); category.SelectedIndex=0; }
            catch(Exception ex) { MessageBox.Show("Не удалось загрузить категории. Проверьте подключение к SQL Server.\n"+ex.Message,"Ошибка базы данных",MessageBoxButtons.OK,MessageBoxIcon.Error); }
        }
        private void LoadCatalog()
        {
            try { catalog=DataAccess.Query("SELECT ProductId,ProductName,Manufacturer,CategoryName,SubcategoryName,Composition,Description,Price,DiscountPrice,TotalStock,ImagePath FROM vw_ProductCatalog ORDER BY ProductName"); ApplyFilters(); }
            catch(Exception ex) { MessageBox.Show("Не удалось загрузить каталог. Сначала выполните Database\\CreateDatabase.sql и проверьте строку подключения.\n"+ex.Message,"Ошибка базы данных",MessageBoxButtons.OK,MessageBoxIcon.Error); }
        }
        private void ApplyFilters()
        {
            if(catalog==null) return;
            var view=new DataView(catalog); string term=search.Text.Trim().Replace("'","''");
            string filter="";
            if(term.Length>0) filter="(ProductName LIKE '%"+term+"%' OR Description LIKE '%"+term+"%')";
            if(category.SelectedItem is CategoryItem ci && ci.Id>0) filter+=(filter.Length>0?" AND ":"")+"CategoryName = '"+ci.Name.Replace("'","''")+"'";
            view.RowFilter=filter;
            if(sort.SelectedIndex==1) view.Sort="DiscountPrice ASC"; else if(sort.SelectedIndex==2) view.Sort="DiscountPrice DESC"; else view.Sort="ProductName ASC";
            grid.DataSource=view;
            if(grid.Columns.Contains("ProductId")) grid.Columns["ProductId"].Visible=false;
            if(grid.Columns.Contains("Description")) grid.Columns["Description"].Visible=false;
            if(grid.Columns.Contains("ImagePath")) grid.Columns["ImagePath"].Visible=false;
            if(grid.Columns.Contains("Composition")) grid.Columns["Composition"].HeaderText="Состав";
            if(grid.Columns.Contains("ProductName")) grid.Columns["ProductName"].HeaderText="Наименование";
            if(grid.Columns.Contains("Manufacturer")) grid.Columns["Manufacturer"].HeaderText="Производитель";
            if(grid.Columns.Contains("CategoryName")) grid.Columns["CategoryName"].HeaderText="Категория";
            if(grid.Columns.Contains("SubcategoryName")) grid.Columns["SubcategoryName"].HeaderText="Подкатегория";
            if(grid.Columns.Contains("Price")) grid.Columns["Price"].HeaderText="Цена, руб.";
            if(grid.Columns.Contains("DiscountPrice")) grid.Columns["DiscountPrice"].HeaderText="Цена со скидкой, руб.";
            if(grid.Columns.Contains("TotalStock")) grid.Columns["TotalStock"].HeaderText="Остаток";
        }
        private void UpdatePreview()
        {
            if (grid.CurrentRow == null || !grid.Columns.Contains("ImagePath")) return;
            try
            {
                string path = Convert.ToString(grid.CurrentRow.Cells["ImagePath"].Value);
                if (preview.Image != null) { var old = preview.Image; preview.Image = null; old.Dispose(); }
                if (!string.IsNullOrWhiteSpace(path) && System.IO.File.Exists(path)) preview.Image = Image.FromFile(path);
                productInfo.Text = Convert.ToString(grid.CurrentRow.Cells["ProductName"].Value) + "\n\nПроизводитель: " + Convert.ToString(grid.CurrentRow.Cells["Manufacturer"].Value) + "\n\nСостав: " + Convert.ToString(grid.CurrentRow.Cells["Composition"].Value) + "\n\n" + Convert.ToString(grid.CurrentRow.Cells["Description"].Value);
            }
            catch { productInfo.Text = "Изображение отсутствует"; }
        }
        private void HighlightLowStock(object sender, DataGridViewRowPrePaintEventArgs e)
        {
            var row=grid.Rows[e.RowIndex]; if(row.DataBoundItem is DataRowView drv && drv.Row.Table.Columns.Contains("TotalStock") && Convert.ToInt32(drv["TotalStock"])<=3) row.DefaultCellStyle.BackColor=Color.FromArgb(255,128,128);
        }
        private void Login(object sender, EventArgs e)
        {
            string login=Microsoft.VisualBasic.Interaction.InputBox("Введите логин из списка демонстрационных пользователей:","Вход в систему"); if(string.IsNullOrWhiteSpace(login)) return;
            try { var t=DataAccess.Query("SELECT u.UserId,u.LastName,u.FirstName,u.MiddleName,r.RoleName FROM Users u INNER JOIN Roles r ON r.RoleId=u.RoleId WHERE u.Login=@login",new SqlParameter("@login",SqlDbType.NVarChar,50){Value=login.Trim()});
                if(t.Rows.Count==0) { MessageBox.Show("Пользователь с таким логином не найден. Проверьте логин из README.md.","Вход не выполнен",MessageBoxButtons.OK,MessageBoxIcon.Warning); return; }
                var r=t.Rows[0]; currentUserId=Convert.ToInt32(r["UserId"]); currentFio=string.Join(" ",new[]{r["LastName"].ToString(),r["FirstName"].ToString(),r["MiddleName"].ToString()}.Where(x=>!string.IsNullOrWhiteSpace(x))); currentRole=r["RoleName"].ToString(); UpdateAccess();
            } catch(Exception ex) { MessageBox.Show("Ошибка авторизации: "+ex.Message,"Ошибка",MessageBoxButtons.OK,MessageBoxIcon.Error); }
        }
        private void UpdateAccess()
        {
            status.Text="Вы вошли как: "+currentFio+" ("+currentRole+")"; loginButton.Enabled=!currentUserId.HasValue; logoutButton.Enabled=currentUserId.HasValue; orderButton.Enabled=currentUserId.HasValue; ordersButton.Enabled=currentRole=="Менеджер"||currentRole=="Администратор"; search.Enabled=currentUserId.HasValue; category.Enabled=currentUserId.HasValue; sort.Enabled=currentUserId.HasValue;
        }
        private void CreateOrder(object sender, EventArgs e)
        {
            if(!currentUserId.HasValue) return;
            if(grid.CurrentRow==null) { MessageBox.Show("Выберите товар в каталоге."); return; }
            int productId=Convert.ToInt32(grid.CurrentRow.Cells["ProductId"].Value);
            using(var form=new OrderDialog(productId))
            {
                if(form.ShowDialog(this)==DialogResult.OK)
                {
                    try { SaveOrder(form.CustomerId,form.Lines); MessageBox.Show("Заказ успешно оформлен. Остатки обновлены.","Готово",MessageBoxButtons.OK,MessageBoxIcon.Information); LoadCatalog(); }
                    catch(Exception ex) { MessageBox.Show("Не удалось оформить заказ: "+ex.Message,"Ошибка",MessageBoxButtons.OK,MessageBoxIcon.Error); }
                }
            }
        }
        private void SaveOrder(int customerId, System.Collections.Generic.List<OrderLine> lines)
        {
            using(var c=DataAccess.OpenConnection()) using(var tx=c.BeginTransaction())
            try {
                int orderId; using(var cmd=new SqlCommand("INSERT INTO Orders(CustomerId,CreatedByUserId) OUTPUT INSERTED.OrderId VALUES(@customer,@user)",c,tx)){cmd.Parameters.AddWithValue("@customer",customerId);cmd.Parameters.AddWithValue("@user",currentUserId.Value);orderId=Convert.ToInt32(cmd.ExecuteScalar());}
                foreach(var line in lines){int changed=DataAccess.Execute("UPDATE ProductVariants SET Stock=Stock-@q WHERE VariantId=@id AND Stock>=@q",new[]{new SqlParameter("@q",line.Quantity),new SqlParameter("@id",line.VariantId)},tx,c);if(changed!=1)throw new Exception("Недостаточный остаток для позиции: "+line.Name);DataAccess.Execute("INSERT INTO OrderItems(OrderId,VariantId,Quantity,UnitPrice) VALUES(@o,@v,@q,@p)",new[]{new SqlParameter("@o",orderId),new SqlParameter("@v",line.VariantId),new SqlParameter("@q",line.Quantity),new SqlParameter("@p",line.UnitPrice)},tx,c);}
                tx.Commit();
            } catch { tx.Rollback(); throw; }
        }
        private void ShowOrders(object sender,EventArgs e)
        {
            using(var f=new OrdersForm(currentRole=="Администратор",currentUserId.Value)) f.ShowDialog(this); LoadCatalog();
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();
            // 
            // MainForm
            // 
            this.ClientSize = new System.Drawing.Size(435, 342);
            this.Name = "MainForm";
            this.ResumeLayout(false);

        }
    }
    public class CategoryItem { public int Id; public string Name; public CategoryItem(int id,string name){Id=id;Name=name;} public override string ToString(){return Name;} }
}
