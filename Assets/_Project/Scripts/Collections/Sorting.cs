using System;

namespace TSim.Collections
{
    // Kendi sıralama algoritmalarımız (kural: List.Sort, Array.Sort ve OrderBy oyun kodunda yasak).
    // Hangisi nerede kullanılıyor (sunum sayfa 17):
    //   InsertionSort : teslimat defterine kayıtlar tek tek eklenir; liste hep neredeyse sıralı -> O(n)
    //   MergeSort     : iş panosu (çok sütunlu tablo); kararlı, eşitlerde önceki sıra korunur
    //   QuickSort     : 10.000 satırlık skor tablosu; yerinde (ek dizi yok), ortalama O(n log n)
    // Bağlı listede Merge Sort (vagonları otomatik dizme) DoublyLinkedList.MergeSort içinde.
    //
    // Karşılaştırma bir Comparison<T> ile verilir: cmp(a, b) < 0 ise a, b'den önce gelir.
    // Hepsi bellek ayırmaz: Merge Sort'un yardımcı dizisini çağıran bir kez ayırıp verir.
    public static class Sorting
    {
        // ------------------------------------------------------------ Insertion Sort
        // Elemanları soldan sağa tek tek alır; her birini, solundaki sıralı kısımda doğru yere
        // kaydırarak yerleştirir (iskambil kağıdı dizer gibi).
        // En kötü O(n²) | neredeyse sıralıysa O(n) | kararlı | yerinde
        public static void InsertionSort<T>(T[] a, int count, Comparison<T> cmp) => InsertionSort(a, 0, count - 1, cmp);

        // a[lo..hi] aralığını sıralar (Hybrid Quick Sort küçük parçalar için bunu çağırır).
        public static void InsertionSort<T>(T[] a, int lo, int hi, Comparison<T> cmp)
        {
            for (int i = lo + 1; i <= hi; i++)
            {
                T key = a[i];          // yerleştirilecek eleman
                int j = i - 1;         // solundaki sıralı kısmın sonu

          
                while(j >= lo  && cmp(a[j],key  ) > 0)
                {
                    a[j + 1] = a[j ];
                    j--;
                }
                a[j+1]= key;
               
            }
        }

        // ------------------------------------------------------------ Merge Sort
        // Diziyi ikiye böl, iki yarıyı ayrı ayrı sırala, sonra iki sıralı yarıyı birleştir (merge).
        // O(n log n) her durumda | kararlı | O(n) ek bellek (buffer: en az count elemanlı, bir kez ayrılır)
        public static void MergeSort<T>(T[] a, int count, T[] buffer, Comparison<T> cmp)
        {
            if (count > 1) MergeSort(a, 0, count - 1, buffer, cmp);
        }

        private static void MergeSort<T>(T[] a, int lo, int hi, T[] buffer, Comparison<T> cmp)
        {
            if (lo >= hi) return;
            int mid = (lo + hi) / 2;
            MergeSort(a, lo, mid, buffer, cmp);
            MergeSort(a, mid + 1, hi, buffer, cmp);
            Merge(a, lo, mid, hi, buffer, cmp);
        }

        // a[lo..mid] ve a[mid+1..hi] ayrı ayrı sıralı; ikisini a[lo..hi] içinde tek sıralı kısım yap.
        public static void Merge<T>(T[] a, int lo, int mid, int hi, T[] buffer, Comparison<T> cmp)
        {
            int i = lo;        // sol yarıda sıradaki
            int j = mid + 1;   // sağ yarıda sıradaki
            int k = lo;        // buffer'da yazılacak yer

          
            while(i <= mid && j <= hi)
            {
                if (cmp(a[i], a[j]) <= 0) buffer[k++] = a[i++];
                else buffer[k++] = a[j++];
            }
            while (i <= mid) buffer[k++] = a[i++];
            while (j <= hi) buffer[k++] = a[j++];
            for (int t = lo; t <= hi; t++) a[t] = buffer[t];
            
        }

        // Hybrid Quick Sort
        // Bir pivot seç; ondan küçükleri sola, büyükleri sağa at (partition); iki tarafı ayrı sırala.
        // "Hybrid": 16 elemandan küçük parçalarda Insertion Sort daha hızlı, ona geçilir.
        // Pivot: üç elemanın ortancası (sıralı veride O(n²)'ye düşmesin diye).
        // Ortalama O(n log n) | en kötü O(n²) (çok nadir) | yerinde | kararlı değil
        private const int SmallRange = 16;

        public static void QuickSort<T>(T[] a, int count, Comparison<T> cmp)
        {
            if (count > 1) QuickSort(a, 0, count - 1, cmp);
        }

        private static void QuickSort<T>(T[] a, int lo, int hi, Comparison<T> cmp)
        {
            while (hi - lo >= SmallRange)
            {
                int p = Partition(a, lo, hi, cmp);
                // Küçük tarafı özyineleme ile, büyük tarafı döngüyle sırala: yığın derinliği O(log n) kalır.
                if (p - lo < hi - p) { QuickSort(a, lo, p - 1, cmp); lo = p + 1; }
                else { QuickSort(a, p + 1, hi, cmp); hi = p - 1; }
            }
            InsertionSort(a, lo, hi, cmp);
        }

        // Pivotu (üçün ortancası) a[hi]'ye koy, a[lo..hi]'yi böl, pivotun son yerini döndür.
        public static int Partition<T>(T[] a, int lo, int hi, Comparison<T> cmp)
        {
            int mid = lo + (hi - lo) / 2;
            if (cmp(a[mid], a[lo]) < 0) Swap(a, mid, lo);
            if (cmp(a[hi], a[lo]) < 0) Swap(a, hi, lo);
            if (cmp(a[mid], a[hi]) < 0) Swap(a, mid, hi);   // artık a[hi] = üçün ortancası
            T pivot = a[hi];

            int i = lo - 1;    // pivottan küçüklerin son yeri

        
            for(int j=lo;j< hi ; j++)
            {
                if (cmp(a[j], pivot ) < 0)
                {
                    i++;
                    Swap(a, i,j );
                }
            }
            Swap(a, i + 1,hi);
            return i+1;
            
        }

        public static void Swap<T>(T[] a, int i, int j)
        {
            T t = a[i];
            a[i] = a[j];
            a[j] = t;
        }
    }
}
