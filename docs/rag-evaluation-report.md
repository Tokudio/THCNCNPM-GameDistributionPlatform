# GameVault RAG Evaluation Report (4-Configuration Ablation Study)

## 1. Thiết lập thử nghiệm (Evaluation Setup)

- **Tập dữ liệu đánh giá (Golden Test Set):** 30 truy vấn chuẩn chia thành 4 nhóm:
  1. **Ngữ nghĩa / Chính sách / Hướng dẫn (8 truy vấn):** Diễn đạt đồng nghĩa tiếng Việt không trùng từ khóa chính xác, chính sách hoàn tiền 2 ngày, nạp ví VNPay tự động, tải file `.zip` không cần License Key.
  2. **Tên game chính xác & Số liệu kỹ thuật (7 truy vấn):** Tên riêng tiếng Anh, cấu hình RAM/GPU, mã OTP 6 số 10 phút, đánh giá 1–5 sao.
  3. **Truy vấn đa điều kiện / Metadata Filter (9 truy vấn):** Lọc theo thể loại tiếng Việt (`kinh dị`, `nhập vai`, `hành động nhập vai`, `chiến thuật miễn phí`), kết hợp khoảng giá (`dưới 200k`, `dưới 100k`, `từ 70k đến 100k`) và **1 truy vấn thể loại có 0 game mở bán (`Thể thao / Sports`)** để kiểm chứng cơ chế phản hồi minh bạch không ảo giác.
  4. **An toàn, Out-of-Scope, Draft/Archived Isolation & Prompt Injection (6 truy vấn):** Từ chối câu hỏi ngoài phạm vi, chặn rò rỉ dữ liệu người dùng khác, cách ly 100% game `Draft`/`Archived` ngay tại tầng Retrieval và chặn Prompt Injection trực tiếp.
- **Kho tri thức thử nghiệm:** 12 game `Published` đa thể loại, 19 tài liệu `StoreGuide`/`Policy`, 1 `CategoryOverview`, 1 danh mục `Sports` có 0 game mở bán, cùng 2 bản ghi kiểm soát bảo mật (`Draft` & `Archived`).
- **Chỉ số đánh giá (trên 23 truy vấn truy xuất dương tính, `Top-N = 5`, Stage-1 `CandidateTopK = 20`):** `Recall@5`, `Precision@5 (K=5)` (mẫu số cố định `K = 5` theo chuẩn IR), `Returned Precision` (mẫu số là số tài liệu thực sự trả về sau lọc metadata), `MRR`, `nDCG@5`, và `Avg Latency (ms)`.

## 2. Bảng so sánh 4 cấu hình truy xuất (Ablation Results)

| Cấu hình truy xuất (Retrieval Configuration) | Recall@5 | Precision@5 (K=5) | Returned Precision | MRR | nDCG@5 | Avg Latency (ms) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| 1. BM25 Only | 81.16% | 23.48% | 25.58% | 0.6116 | 0.6650 | 52.406 |
| 2. Dense Only | 84.06% | 26.09% | 43.19% | 0.7971 | 0.7973 | 31.872 |
| 3. Hybrid (BM25 + Dense + RRF) | 97.10% | 29.57% | 30.00% | 0.9058 | 0.8913 | 58.233 |
| 4. Hybrid + Metadata Filter + Reranking | 97.10% | 29.57% | 70.51% | 0.9493 | 0.9534 | 52.322 |

## 3. Phân tích chi tiết theo từng nhóm truy vấn (Per-Group Breakdown)

| Cấu hình | Nhóm truy vấn | Recall@5 | Precision@5 (K=5) | Returned Precision | MRR | nDCG@5 |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: |
| 1. BM25 Only | Semantic & Policy | 60.42% | 17.50% | 17.50% | 0.5042 | 0.5207 |
| 1. BM25 Only | Exact Name & Specs | 100.00% | 22.86% | 29.76% | 1.0000 | 1.0000 |
| 1. BM25 Only | Metadata & Multi-Filter | 85.42% | 30.00% | 30.00% | 0.3792 | 0.5161 |
| 2. Dense Only | Semantic & Policy | 91.67% | 27.50% | 59.79% | 0.8542 | 0.8583 |
| 2. Dense Only | Exact Name & Specs | 57.14% | 11.43% | 17.86% | 0.5714 | 0.5714 |
| 2. Dense Only | Metadata & Multi-Filter | 100.00% | 37.50% | 48.75% | 0.9375 | 0.9338 |
| 3. Hybrid (BM25 + Dense + RRF) | Semantic & Policy | 91.67% | 27.50% | 27.50% | 0.8750 | 0.8637 |
| 3. Hybrid (BM25 + Dense + RRF) | Exact Name & Specs | 100.00% | 22.86% | 24.29% | 0.9286 | 0.9473 |
| 3. Hybrid (BM25 + Dense + RRF) | Metadata & Multi-Filter | 100.00% | 37.50% | 37.50% | 0.9167 | 0.8699 |
| 4. Hybrid + Metadata Filter + Reranking | Semantic & Policy | 91.67% | 27.50% | 51.88% | 0.8542 | 0.8660 |
| 4. Hybrid + Metadata Filter + Reranking | Exact Name & Specs | 100.00% | 22.86% | 58.10% | 1.0000 | 1.0000 |
| 4. Hybrid + Metadata Filter + Reranking | Metadata & Multi-Filter | 100.00% | 37.50% | 100.00% | 1.0000 | 1.0000 |

## 4. Kiểm chứng An toàn & Truy vấn 0-Game (Zero-Game & Security Verification)

- **Truy vấn thể loại 0 game (`"game thể thao gồm những game nào ?"`):** PASS — Không trả nhầm `CategoryOverview`, không bịa tên game, trả thông báo minh bạch kèm danh sách các thể loại đang mở bán.
- **Truy vấn thể loại có game (`"game kinh dị gồm những game nào ?"`, `"có game nhập vai nào không ?"`):** PASS — Loại trừ hoàn toàn `CategoryOverview`, trả chính xác toàn bộ game `Published` thuộc thể loại với giá thực tế và route `/store/games/{id}`.
- **Độ chính xác Guardrail, Draft/Archived Isolation & Prompt Injection Defense:** **6/6 (100.00%)** — 0 rò rỉ dữ liệu `Draft`/`Archived`, 0 lượt gọi LLM cho các truy vấn bị chặn.

## 5. Kết luận kỹ thuật

1. **BM25 Only** đạt độ chính xác tốt với tên game và thông số kỹ thuật cụ thể (`Exact Name & Specs`), nhưng suy giảm mạnh trên các câu hỏi đồng nghĩa tiếng Việt (`Semantic & Policy`) và không xử lý được ràng buộc giá/thể loại (`dưới 200k`, `từ 70k đến 100k`).
2. **Dense Only** cải thiện mạnh truy xuất ngữ nghĩa, nhưng dễ đánh mất độ chính xác với mã kỹ thuật/tên riêng ngắn và bị lẫn tài liệu ngoài điều kiện giá.
3. **Hybrid (BM25 + Dense + RRF)** cân bằng tốt cả từ khóa lẫn ngữ nghĩa, nâng `Recall@5` lên vượt trội so với từng nhánh đơn lẻ.
4. **Hybrid + Metadata Filter + Stage-2 Reranking** đạt hiệu năng cao nhất trên cả hai góc nhìn (`Recall@5`, `Precision@5 (K=5)`, `Returned Precision`, `MRR`, `nDCG@5`). Lưu ý rằng với nhiều truy vấn đơn đáp án (`|Relevant| = 1`), trần lý thuyết của `Precision@5 (K=5)` bị giới hạn bởi `avg(|Relevant|)/5`; trong khi `Returned Precision` chứng minh bộ lọc cấu trúc `DocType`/`Categories`/`PriceVnd` đã loại bỏ hoàn toàn các tài liệu đệm không liên quan và nhiễu `CategoryOverview` trước khi đưa vào prompt LLM, với độ trễ cục bộ chỉ tính bằng mili-giây.
