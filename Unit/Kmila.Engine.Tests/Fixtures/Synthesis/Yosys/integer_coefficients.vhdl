library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

-- A sum of products by the elements of a constant array of integers, each named by a loop's index (as a FIR's
-- taps): each coefficient is all of its integer, not its lowest bit.
entity integer_coefficients is
  port (clk : in std_logic;
        x0, x1, x2, x3 : in signed(7 downto 0);
        y   : out signed(15 downto 0));
end entity;

architecture rtl of integer_coefficients is
  type int_array is array (0 to 3) of integer;
  constant C : int_array := (6, 10, 12, 20);
  type sample_array is array (0 to 3) of signed(7 downto 0);
begin
  process (clk)
    variable s   : sample_array;
    variable acc : integer;
  begin
    if rising_edge(clk) then
      s := (x0, x1, x2, x3);
      acc := 0;
      for i in 0 to 3 loop
        acc := acc + to_integer(s(i)) * C(i);
      end loop;
      y <= to_signed(acc, 16);
    end if;
  end process;
end architecture;
