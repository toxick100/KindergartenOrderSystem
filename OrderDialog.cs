using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace Kindergarten15
{
    public class OrderDialog : Form
    {
        private ComboBox customers = new ComboBox(), products = new ComboBox(), variants = new ComboBox();
        private NumericUpDown quantity = new NumericUpDown();
        private Label price = new Label();
        private DataGridView cart = new DataGridView();

        public int CustomerId => ((CustomerItem)customers.SelectedItem).Id;
        public List<OrderLine> Lines { get; } = new List<OrderLine>();

        public OrderDialog(int initialProductId)
        {
            Text = "Формирование заказа"; Width = 780; Height = 570; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
            AddLabel("Покупатель:", 15, 18); customers.SetBounds(140, 14, 590, 27); Controls.Add(customers);
            AddLabel("Товар:", 15, 58); products.SetBounds(140, 54, 590, 27); products.DropDownStyle = ComboBoxStyle.DropDownList; products.SelectedIndexChanged += (s, e) => LoadVariants(); Controls.Add(products);
            AddLabel("Размер / фасовка:", 15, 98); variants.SetBounds(140, 94, 260, 27); variants.DropDownStyle = ComboBoxStyle.DropDownList; variants.SelectedIndexChanged += (s, e) => UpdatePrice(); Controls.Add(variants);
            AddLabel("Количество:", 420, 98); quantity.SetBounds(500, 94, 90, 27); quantity.Minimum = 1; quantity.Maximum = 999; Controls.Add(quantity);
            price.SetBounds(140, 130, 300, 25); Controls.Add(price);
            var add = new Button { Text = "Добавить позицию", Bounds = new Rectangle(500, 128, 150, 30) }; add.Click += AddLine; Controls.Add(add);
            cart.SetBounds(15, 170, 735, 290); cart.ReadOnly = true; cart.AllowUserToAddRows = false; cart.AllowUserToDeleteRows = false; cart.SelectionMode = DataGridViewSelectionMode.FullRowSelect; cart.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; cart.DataSource = CartTable(); Controls.Add(cart);
            var remove = new Button { Text = "Удалить выбранную", Bounds = new Rectangle(15, 475, 145, 32) }; remove.Click += RemoveLine; Controls.Add(remove);
            var cancel = new Button { Text = "Отмена", Bounds = new Rectangle(480, 475, 100, 32), DialogResult = DialogResult.Cancel }; Controls.Add(cancel);
            var ok = new Button { Text = "Подтвердить заказ", Bounds = new Rectangle(590, 475, 160, 32) }; ok.Click += (s, e) => { if (Lines.Count == 0) { MessageBox.Show("Добавьте хотя бы одну позицию."); return; } DialogResult = DialogResult.OK; Close(); }; Controls.Add(ok); CancelButton = cancel;
            Load += (s, e) => LoadInitial(initialProductId);
        }

        private void AddLabel(string text, int x, int y) { Controls.Add(new Label { Text = text, AutoSize = true, Location = new Point(x, y + 5) }); }

        private void LoadInitial(int initialProductId)
        {
            try
            {
                var c = DataAccess.Query("SELECT CustomerId,LastName+' '+FirstName+' '+ISNULL(MiddleName,'') FROM Customers ORDER BY LastName"); foreach (DataRow r in c.Rows) customers.Items.Add(new CustomerItem(Convert.ToInt32(r[0]), r[1].ToString())); if (customers.Items.Count > 0) customers.SelectedIndex = 0;
                var p = DataAccess.Query("SELECT ProductId,ProductName FROM Products ORDER BY ProductName"); foreach (DataRow r in p.Rows) products.Items.Add(new ProductChoice(Convert.ToInt32(r[0]), r[1].ToString()));
                for (int i = 0; i < products.Items.Count; i++) if (((ProductChoice)products.Items[i]).Id == initialProductId) { products.SelectedIndex = i; break; }
                if (products.SelectedIndex < 0 && products.Items.Count > 0) products.SelectedIndex = 0;
            }
            catch (Exception ex) { MessageBox.Show("Не удалось загрузить данные: " + ex.Message); }
        }

        private void LoadVariants()
        {
            variants.Items.Clear(); if (!(products.SelectedItem is ProductChoice p)) return;
            try { var t = DataAccess.Query("SELECT pv.VariantId,s.SizeName,pv.Stock,CAST(CASE WHEN NOT EXISTS(SELECT 1 FROM Orders o JOIN OrderItems oi ON oi.OrderId=o.OrderId JOIN ProductVariants x ON x.VariantId=oi.VariantId WHERE x.ProductId=pr.ProductId AND o.OrderDate>=DATEADD(month,DATEDIFF(month,0,GETDATE())-1,0) AND o.OrderDate<DATEADD(month,DATEDIFF(month,0,GETDATE()),0)) THEN ROUND(pr.Price*0.75,2) ELSE pr.Price END AS decimal(18,2)) FROM ProductVariants pv JOIN Sizes s ON s.SizeId=pv.SizeId JOIN Products pr ON pr.ProductId=pv.ProductId WHERE pr.ProductId=@id AND pv.Stock>0", new SqlParameter("@id", p.Id)); foreach (DataRow r in t.Rows) variants.Items.Add(new VariantItem(Convert.ToInt32(r[0]), r[1].ToString(), Convert.ToInt32(r[2]), Convert.ToDecimal(r[3]))); if (variants.Items.Count > 0) variants.SelectedIndex = 0; else price.Text = "Нет доступных остатков"; } catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void UpdatePrice() { if (variants.SelectedItem is VariantItem v) { price.Text = "Цена: " + v.Price.ToString("0.00") + " руб. Остаток: " + v.Stock; } }

        private void AddLine(object s, EventArgs e)
        {
            if (!(variants.SelectedItem is VariantItem v)) { MessageBox.Show("Выберите доступный размер / фасовку."); return; }
            if (quantity.Value > v.Stock) { MessageBox.Show("Количество превышает доступный остаток."); return; }
            var p = (ProductChoice)products.SelectedItem; var existing = Lines.Find(x => x.VariantId == v.Id);
            if (existing != null) { if (existing.Quantity + (int)quantity.Value > v.Stock) { MessageBox.Show("Суммарное количество превышает остаток."); return; } existing.Quantity += (int)quantity.Value; }
            else Lines.Add(new OrderLine(v.Id, p.Name + " — " + v.Name, (int)quantity.Value, v.Price, v.Stock));
            RefreshCart();
        }

        private DataTable CartTable() { var t = new DataTable(); t.Columns.Add("Позиция"); t.Columns.Add("Количество", typeof(int)); t.Columns.Add("Цена", typeof(decimal)); t.Columns.Add("Сумма", typeof(decimal)); return t; }
        private void RefreshCart() { var t = CartTable(); foreach (var x in Lines) t.Rows.Add(x.Name, x.Quantity, x.UnitPrice, x.Quantity * x.UnitPrice); cart.DataSource = t; }
        private void RemoveLine(object s, EventArgs e) { if (cart.CurrentRow == null) return; int i = cart.CurrentRow.Index; if (i >= 0 && i < Lines.Count) { Lines.RemoveAt(i); RefreshCart(); } }
    }

    public class OrderLine { public int VariantId, Quantity, Available; public string Name; public decimal UnitPrice; public OrderLine(int id, string n, int q, decimal p, int a) { VariantId = id; Name = n; Quantity = q; UnitPrice = p; Available = a; } }
    public class CustomerItem { public int Id; public string Name; public CustomerItem(int id, string n) { Id = id; Name = n; } public override string ToString() => Name; }
    public class VariantItem { public int Id, Stock; public string Name; public decimal Price; public VariantItem(int id, string n, int s, decimal p) { Id = id; Name = n; Stock = s; Price = p; } public override string ToString() => Name + " (остаток: " + Stock + ")"; }

    // ИСПРАВЛЕННЫЙ КЛАСС: поле Name теперь public
    public class ProductChoice
    {
        public int Id;
        public string Name; // <--- БЫЛО private, СТАЛО public
        public ProductChoice(int id, string name) { Id = id; Name = name; }
        public override string ToString() => Name;
    }
}