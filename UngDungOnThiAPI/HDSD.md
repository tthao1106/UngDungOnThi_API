HƯỚNG DẪN SỬ DỤNG

1. Nhớ cài .NET SDK tương ứng 
2. Nếu chưa cài thì dùng Visual Studio tải các package sau ở Tools->Manage Package 
    Microsoft.EntityFrameworkCore.Sqlite
    Microsoft.EntityFrameworkCore.Design
    Swashbuckle.AspNetCore (nên cài bản thấp, khoảng 9.0.0 là ổn định)
3. Cách chạy project 
    a. Mở bằng VsCode
    b. Mở terminal tại UngDungOnThiAPI/UngDungOnThiAPI (cùng hàng với file .csproj) cho chạy:       dotnet restore
    c. Chạy tiếp: dotnet build
    d. Khi ok sẽ trả về một đường link localhost VD: Now listening on: http://localhost:5270
    e. Mở Swagger: http://localhost:5270/swagger (xem số cổng ở bước d)
4. Data được lưu tại Data/study_app.db, trong này đã bao gồm tất cả dữ liệu mẫu, bảng, nếu muốn chỉnh sửa hay thêm dữ liệu test, tải ứng dụng mới tại: https://sqlitebrowser.org/ và Open Database bằng file Data/study_app.db (rồi dùng như SSMS bình thường) nhưng tốt nhất là không nên sửa, có vấn đề báo tthao
5. Hiện tại t chỉ demo cái lấy danh sách môn học bằng link /api/subject là hiển thị JSON của môn học, khi mng viết chức năng thì tự thêm Controller mới, lưu ý cách đặc tên tránh bị config (có config thì sửa dần th bic sao giờ)
6. Cài đặt vào Flutter
    a. Mở folder Flutter cho chạy: flutter pub add http
    b. Cấu hình lại đường link baseURL như hướng dẫn bài 10 của thầy
    c. Rồi làm tiếp thoi!! Có gì hỏi t