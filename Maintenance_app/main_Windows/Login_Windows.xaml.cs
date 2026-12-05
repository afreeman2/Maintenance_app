using DevExpress.Xpf.Core;
using DevExpress.XtraReports.Design;
using MahApps.Metro.Controls;
using Maintenance_app.converts;
using Maintenance_app.DatabContext;
using Maintenance_app.dbContext;
using Maintenance_app.models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.EntityFrameworkCore;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace Maintenance_app.main_Windows
{
    /// <summary>
    /// Interaction logic for Login_Windows.xaml
    /// </summary>
    public partial class Login_Windows : MetroWindow
    {
        #region تهيئة نافذة الدخول وتحميل المستخدمين
        // تحتفظ القائمة بالمستخدمين النشطين لاختيار الحساب قبل التحقق من كلمة مروره.
        ObservableCollection<T_SystemUser> users_list;
        // يحتفظ بمواقع الفرع المختار ويرفض نتائج التحميل التي تعود بعد تغيير الفرع.
        private List<T_Location> _branchLocations = new();
        private int _branchLoadRevision;

        public Login_Windows()
        {
            InitializeComponent();
            Width = Math.Min(Width, SystemParameters.WorkArea.Width - 24);
            Height = Math.Min(Height, SystemParameters.WorkArea.Height - 24);
            MinHeight = Math.Min(MinHeight, Height);
        }
        private async Task LoadUsersAsync()
        {
            try
            {
                DbContextHelper.InitOptions(
                    App.ConnectionString
                );

                await using var db = new Maintenance_DabaseContext(DbContextHelper.Options);

                var branches = await db.T_Branches
                    .Where(branch => branch.st == true)
                    .AsNoTracking()
                    .OrderBy(branch => branch.Branch)
                    .ThenBy(branch => branch.Branch_ID)
                    .ToListAsync();

                // يبدأ الدخول باختيار الفرع؛ ولا تُحمّل الحسابات إلا بعد تحديده.
                cboBranch.ItemsSource = branches;
                cboUserFullName.ItemsSource = null;
                users_list = new ObservableCollection<T_SystemUser>();
                _branchLocations.Clear();

                if (branches.Count == 1)
                    cboBranch.SelectedItem = branches[0];
                else
                    cboBranch.Focus();

            }
            catch (Exception ex)
            {

                Maintenance_app.Dashboard.UiMessages.Show(this, "منظومة الخدمات والصيانة", $"خطأ {ex.Message}", MessageBoxButton.OK, MessageBoxImage.Error);


            }
        }

        private async Task LoadUsersForBranchAsync(short branchId)
        {
            int revision = ++_branchLoadRevision;
            await using var db = new Maintenance_DabaseContext(DbContextHelper.Options);

            // تقصر قائمة الحسابات والمواقع على الفرع المختار كي لا تختلط سجلات الفروع.
            var users = await db.T_SystemUsers
                .Where(user => user.st == true && user.Branch_ID == branchId)
                .AsNoTracking()
                .OrderBy(user => user.User_Name)
                .ToListAsync();

            var locations = await db.T_Locations
                .Where(location => location.Branch_ID == branchId)
                .AsNoTracking()
                .Include(location => location.Branch)
                .OrderBy(location => location.Location_ID)
                .ToListAsync();

            if (revision != _branchLoadRevision || cboBranch.SelectedItem is not T_Branch selectedBranch || selectedBranch.Branch_ID != branchId)
                return;

            _branchLocations = locations;
            users_list = new ObservableCollection<T_SystemUser>(users);
            cboUserFullName.ItemsSource = users_list;
            cboUserFullName.SelectedItem = null;
            cboUserFullName.Focus();
        }
        private void LoginSurface_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is TextBlock || e.OriginalSource is Border || e.OriginalSource is System.Windows.Controls.Image)
                if (e.LeftButton == MouseButtonState.Pressed) DragMove();
        }

        #endregion
        #region تأكيد إغلاق شاشة الدخول
        private void out_Click(object sender, RoutedEventArgs e)
        {
            // يستخدم التأكيد أسماء الأزرار العربية ويجعل متابعة العمل الخيار الافتراضي.
            if (Maintenance_app.Dashboard.UiMessages.Confirm(this, "هل تريد إغلاق منظومة الخدمات والصيانة؟", closing: true))
                Application.Current.Shutdown();
        }
        #endregion
        #region التحقق من بيانات الدخول وفتح الرئيسية
        T_SystemUser this_us = null;
        private void BNEXT_Click(object sender, RoutedEventArgs e)
        {


            FieldFeedback.Clear(cboBranch); FieldFeedback.Clear(cboUserFullName); FieldFeedback.Clear(txbPassword);

            if (cboBranch.SelectedItem is not T_Branch selectedBranch)
            {
                FieldFeedback.Reject(cboBranch, "اختر الفرع.");
                return;
            }

            // تحقق المطلوب عند تنفيذ الأمر، ثم ركّز أول خانة ناقصة قبل فك بيانات الحساب.
            if (cboUserFullName.SelectedItem is not T_SystemUser)
            {
                FieldFeedback.Reject(cboUserFullName, "اختر المستخدم.");
                return;
            }
            if (string.IsNullOrEmpty(txbPassword.Password))
            {
                FieldFeedback.Reject(txbPassword, "أدخل كلمة المرور.");
                return;
            }
            try
            {

                this_us = (T_SystemUser)cboUserFullName.SelectedItem;

                if (this_us.Branch_ID != selectedBranch.Branch_ID)
                {
                    FieldFeedback.Reject(cboUserFullName, "حساب المستخدم لا يتبع الفرع المختار.");
                    return;
                }

               

                if (App.decrypt(this_us?.PassWord) != txbPassword.Password)
                {
                    FieldFeedback.Reject(txbPassword, "كلمة المرور غير صحيحة أعد المحاولة.");
                    return;
                }

            }
            catch (Exception ex)
            {

                Maintenance_app.Dashboard.UiMessages.Show(this, "تعذّر تسجيل الدخول", $"خطأ {ex.Message}", MessageBoxButton.OK, MessageBoxImage.Error);


                return;
            }


            var selectedLocation = _branchLocations.FirstOrDefault();
            if (selectedLocation is null)
            {
                Maintenance_app.Dashboard.UiMessages.Show(this, "منظومة الخدمات والصيانة", "لا يوجد موقع مسجل للفرع المختار.", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // تحفظ الجلسة رقم الفرع واسمه وموقعًا تابعًا له قبل فتح النوافذ المعتمدة عليهما.
            App.Branch_ID = selectedBranch.Branch_ID;
            App.Branch_Name = selectedBranch.Branch;
            App.location = selectedLocation;
            App.usname = cboUserFullName.Text;
            App.login_user = this_us;
            App.appuser = this_us;
         
            //***********************************
            MainWindow mi = new MainWindow();

            this.Hide();
            this.ShowInTaskbar = false;
            mi.ShowDialog();

        }

        private async void MetroWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {

                await Task.Yield();

                await LoadUsersAsync();


            }
            catch (Exception ex)
            {

                Maintenance_app.Dashboard.UiMessages.Show(this, "تعذّر تسجيل الدخول", $"خطأ {ex.Message}", MessageBoxButton.OK, MessageBoxImage.Error);


            }
        }

        private async void cboBranch_SelectionChanged(object sender, RoutedEventArgs e)
        {
            _branchLoadRevision++;
            FieldFeedback.Clear(cboBranch);
            FieldFeedback.Clear(cboUserFullName);
            FieldFeedback.Clear(txbPassword);
            _branchLocations.Clear();
            cboUserFullName.ItemsSource = null;
            cboUserFullName.SelectedItem = null;

            if (cboBranch.SelectedItem is not T_Branch branch)
                return;

            try
            {
                await LoadUsersForBranchAsync(branch.Branch_ID);
            }
            catch (Exception ex)
            {
                Maintenance_app.Dashboard.UiMessages.Show(this, "منظومة الخدمات والصيانة", "تعذر تحميل حسابات الفرع. " + ex.GetBaseException().Message, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // لا يستبدل Tag حتى يبقى ربط التحقق متصلًا بعد اختيار المستخدم أو تغييره.
        private void cboUserFullName_SelectionChanged(object sender, RoutedEventArgs e)
        {
            FieldFeedback.Clear(cboUserFullName);
            FieldFeedback.Clear(txbPassword);
        }
        private void cboUserFullName_PreviewKeyUp(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                txbPassword.Focus();
        }

        #endregion
        #region تنبيه لوحة المفاتيح وإظهار كلمة المرور

        // يعيد إخفاء الكلمة عند مغادرة الخانة وزر العين معًا.
        private void PasswordArea_FocusChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is false && PasswordVisibilityButton is not null)
                PasswordVisibilityButton.IsChecked = false;
        }

        // يستخدم محرر DevExpress نفسه كي تبقى القيمة والربط والتحقق في الخانة الأصلية.
        private void PasswordVisibility_Changed(object sender, RoutedEventArgs e)
        {
            if (txbPassword is null) return;

            if (((ToggleButton)sender).IsChecked == true)
                txbPassword.ShowPassword();
            else
                txbPassword.HidePassword();
        }

        // يقرأ حالة المفتاح عند دخول الخانة ويخفي التنبيه عند مغادرتها.
        private void Password_FocusChanged(object sender, DependencyPropertyChangedEventArgs e) => UpdatePasswordCapsLockWarning();

        private void UpdatePasswordCapsLockWarning()
        {
            if (PasswordCapsLockWarning is null) return;

            PasswordCapsLockWarning.Visibility = txbPassword.IsKeyboardFocusWithin && Keyboard.IsKeyToggled(Key.CapsLock)
                ? Visibility.Visible
                : Visibility.Hidden;
        }

        private void txbPassword_PreviewKeyUp(object sender, System.Windows.Input.KeyEventArgs e)
        {
            // حدّث التنبيه بعد تبديل المفتاح مع إبقاء اختصار Enter للدخول.
            if (e.Key == Key.CapsLock)
                UpdatePasswordCapsLockWarning();

            if (e.Key == Key.Enter)
            {
                if (BNEXT.IsEnabled == true)
                    BNEXT_Click(BNEXT, new RoutedEventArgs());
                else
                    cboUserFullName.Focus();
            }
        }

        #endregion

        #region تحديث تحقق كلمة المرور بعد تغيير القيمة
        // يصل الحدث بعد اعتماد القيمة، فيمسح الخطأ فور الكتابة أو الحذف أو اللصق.
        private void txbPassword_EditValueChanged(object sender, DevExpress.Xpf.Editors.EditValueChangedEventArgs e)
        {
            FieldFeedback.Clear(txbPassword);
            txbPassword.SetValue(FieldFeedback.HasValueProperty, !string.IsNullOrEmpty(txbPassword.Password));
            if (string.IsNullOrEmpty(txbPassword.Password) && PasswordVisibilityButton is not null)
                PasswordVisibilityButton.IsChecked = false;
        }
        #endregion
    }
}
