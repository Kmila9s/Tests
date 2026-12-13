-- Ejerce: for con variables (contador integer y bandera boolean) que cuenta los ceros a la izquierda de 16 bits (combinacional).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity vl_leading_zeros is
  port (
    din      : in  std_logic_vector(15 downto 0);
    lz       : out std_logic_vector(4 downto 0);
    all_zero : out std_logic
  );
end entity vl_leading_zeros;

architecture rtl of vl_leading_zeros is
begin
  process (all)
    variable n     : integer range 0 to 16;
    variable found : boolean;
  begin
    n     := 0;
    found := false;
    for i in 15 downto 0 loop
      if not found then
        if din(i) = '1' then
          found := true;
        else
          n := n + 1;
        end if;
      end if;
    end loop;
    lz <= std_logic_vector(to_unsigned(n, 5));
    if found then
      all_zero <= '0';
    else
      all_zero <= '1';
    end if;
  end process;
end architecture rtl;
