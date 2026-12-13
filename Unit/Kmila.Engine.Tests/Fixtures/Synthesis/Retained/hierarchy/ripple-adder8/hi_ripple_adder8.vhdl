-- Ejerce: jerarquia con for generate: sumador de acarreo en cascada de 8 bits formado por 8 instancias de hi_full_adder (instanciacion directa entity work.).
library ieee;
use ieee.std_logic_1164.all;

entity hi_ripple_adder8 is
  port (
    a, b : in  std_logic_vector(7 downto 0);
    cin  : in  std_logic;
    s    : out std_logic_vector(7 downto 0);
    cout : out std_logic
  );
end entity hi_ripple_adder8;

architecture structural of hi_ripple_adder8 is
  signal c : std_logic_vector(8 downto 0);
begin
  c(0) <= cin;

  stages : for i in 0 to 7 generate
    fa : entity work.hi_full_adder
      port map (a => a(i), b => b(i), cin => c(i), s => s(i), cout => c(i + 1));
  end generate stages;

  cout <= c(8);
end architecture structural;
